import asyncio
import bz2
import json
from pathlib import Path
from uuid import uuid4

from fastapi.testclient import TestClient
import pandas as pd
import pytest

from app.config import Settings
from app.main import app, worker
from app.parser.decompressor import DemoFileError, prepare_dem_file, validate_demo_file
from app.parser.metrics_aggregator import aggregate_match_metrics
from app.schemas import IngestCallbackPlayerDto, IngestCallbackRequest, ReplayStatus
from app.worker.redis_consumer import process_queue_message


def test_health_endpoint_returns_ok(monkeypatch):
    monkeypatch.setattr(worker._settings, "enable_redis_worker", False)
    with TestClient(app) as client:
        response = client.get("/health")

    assert response.status_code == 200
    body = response.json()
    assert body["status"] == "ok"
    assert body["redisQueue"] == "queue:demo_parse"


def test_parse_file_endpoint_rejects_non_demo_extension(monkeypatch):
    monkeypatch.setattr(worker._settings, "enable_redis_worker", False)
    with TestClient(app) as client:
        response = client.post(
            "/api/parser/parse-file",
            files={"file": ("notatka.txt", b"hello", "text/plain")},
        )

    assert response.status_code == 422


def test_decompressor_rejects_bad_extension_and_unpacks_bz2(tmp_path: Path):
    bad_file = tmp_path / "invalid.zip"
    bad_file.write_bytes(b"abc")
    with pytest.raises(DemoFileError):
        validate_demo_file(str(bad_file))

    bz_file = tmp_path / "match.dem.bz2"
    bz_file.write_bytes(bz2.compress(b"HL2DEMO_BYTES"))
    validated = validate_demo_file(str(bz_file))
    dem_path, should_cleanup = prepare_dem_file(validated)
    try:
        assert should_cleanup is True
        assert dem_path.read_bytes() == b"HL2DEMO_BYTES"
    finally:
        dem_path.unlink(missing_ok=True)


def test_aggregate_match_metrics_calculates_score_and_player_stats():
    p1, p2 = "76561198000000001", "76561198000000002"
    p3, p4 = "76561198000000003", "76561198000000004"

    player_info = pd.DataFrame(
        [
            {"steamid": p1, "team_number": 3},
            {"steamid": p2, "team_number": 3},
            {"steamid": p3, "team_number": 2},
            {"steamid": p4, "team_number": 2},
        ]
    )
    deaths = pd.DataFrame(
        [
            {
                "total_rounds_played": 0,
                "tick": 100,
                "attacker_steamid": p1,
                "attacker_team_num": 3,
                "user_steamid": p3,
                "user_team_num": 2,
                "assister_steamid": p2,
                "assistedflash": True,
                "headshot": True,
                "weapon": "ak47",
            },
            {
                "total_rounds_played": 0,
                "tick": 200,
                "attacker_steamid": p4,
                "attacker_team_num": 2,
                "user_steamid": p1,
                "user_team_num": 3,
                "assister_steamid": None,
                "assistedflash": False,
                "headshot": False,
                "weapon": "awp",
            },
            {
                "total_rounds_played": 0,
                "tick": 280,
                "attacker_steamid": p2,
                "attacker_team_num": 3,
                "user_steamid": p4,
                "user_team_num": 2,
                "assister_steamid": None,
                "assistedflash": False,
                "headshot": False,
                "weapon": "m4a1",
            },
        ]
    )
    hurts = pd.DataFrame(
        [
            {
                "total_rounds_played": 0,
                "attacker_steamid": p1,
                "attacker_team_num": 3,
                "user_steamid": p3,
                "user_team_num": 2,
                "dmg_health_real": 100,
                "weapon": "ak47",
            },
            {
                "total_rounds_played": 0,
                "attacker_steamid": p2,
                "attacker_team_num": 3,
                "user_steamid": p4,
                "user_team_num": 2,
                "dmg_health_real": 45,
                "weapon": "hegrenade",
            },
        ]
    )
    round_ends = pd.DataFrame([{"total_rounds_played": 0, "winner": 3}])

    score_a, score_b, players = aggregate_match_metrics(player_info, deaths, hurts, round_ends)
    by_sid = {player.steam_id64: player for player in players}

    assert (score_a, score_b) == (1, 0)
    assert by_sid[p1].first_kills == 1
    assert by_sid[p1].headshot_percent == 100.0
    assert by_sid[p2].trade_kills == 1
    assert by_sid[p2].flash_assists == 1.0
    assert by_sid[p2].utility_damage == 45.0
    assert by_sid[p2].clutch_winrate == 100.0
    assert by_sid[p4].dominant_weapon_category == "AWP"


def test_process_queue_message_sends_callback_and_cleans_temp_file(tmp_path: Path):
    demo_file = tmp_path / "premier.dem"
    demo_file.write_bytes(b"FAKE_DEMO")

    job_id = uuid4()
    queue_payload = json.dumps(
        {
            "jobId": str(job_id),
            "userId": str(uuid4()),
            "steamId64": "76561198000000001",
            "tempFilePath": str(demo_file),
            "sourceType": 2,
            "requestedAtUtc": "2026-12-10T20:00:00Z",
        }
    )

    expected_player = IngestCallbackPlayerDto(
        steam_id64="76561198000000001",
        team_side="CT",
        won_match=True,
        kills=20,
        deaths=12,
        assists=4,
        adr=88.5,
        kast=75.0,
        entry_success=60.0,
        first_kills=3,
        first_deaths=2,
        trade_kills=4,
        clutch_winrate=50.0,
        utility_damage=18.2,
        flash_assists=0.4,
        headshot_percent=55.0,
        impact_rating=1.22,
        consistency_index=0.81,
        dominant_weapon_category="Rifle",
    )

    def fake_extractor(raw_path: str, job_id=None):
        assert raw_path == str(demo_file)
        return IngestCallbackRequest(
            job_id=job_id,
            match_id="DEM-12345",
            map_name="de_mirage",
            score_team_a=13,
            score_team_b=9,
            replay_status=ReplayStatus.PARSED,
            players=[expected_player],
        )

    sent_payloads: list[IngestCallbackRequest] = []

    async def fake_sender(payload: IngestCallbackRequest, _: Settings):
        sent_payloads.append(payload)
        return {"matchId": payload.match_id}

    settings = Settings(demo_temp_dir=str(tmp_path), enable_redis_worker=False)
    result = asyncio.run(
        process_queue_message(
            queue_payload,
            settings,
            extractor=fake_extractor,
            sender=fake_sender,
        )
    )

    assert result.replay_status == ReplayStatus.PARSED
    assert len(sent_payloads) == 1
    assert demo_file.exists() is False


def test_process_queue_message_reports_failed_when_file_missing(tmp_path: Path):
    queue_payload = json.dumps(
        {
            "jobId": str(uuid4()),
            "userId": str(uuid4()),
            "steamId64": "76561198000000001",
            "tempFilePath": str(tmp_path / "brak.dem"),
            "sourceType": "SteamGc",
            "requestedAtUtc": "2026-12-10T20:00:00Z",
        }
    )

    sent_payloads: list[IngestCallbackRequest] = []

    async def fake_sender(payload: IngestCallbackRequest, _: Settings):
        sent_payloads.append(payload)
        return None

    settings = Settings(demo_temp_dir=str(tmp_path), enable_redis_worker=False)
    result = asyncio.run(process_queue_message(queue_payload, settings, sender=fake_sender))

    assert result.replay_status == ReplayStatus.FAILED
    assert result.error_message is not None
    assert len(sent_payloads) == 1


def test_aggregate_match_metrics_caps_overkill_damage_using_remaining_hp():
    p1, p2 = "76561198000000001", "76561198000000002"
    player_info = pd.DataFrame(
        [
            {"steamid": p1, "team_number": 3},
            {"steamid": p2, "team_number": 2},
        ]
    )
    hurts = pd.DataFrame(
        [
            {
                "total_rounds_played": 0,
                "tick": 10,
                "attacker_steamid": p1,
                "attacker_team_num": 3,
                "user_steamid": p2,
                "user_team_num": 2,
                "dmg_health": 75,
                "health": 25,
                "weapon": "p250",
            },
            {
                "total_rounds_played": 0,
                "tick": 20,
                "attacker_steamid": p1,
                "attacker_team_num": 3,
                "user_steamid": p2,
                "user_team_num": 2,
                "dmg_health": 150,
                "health": 0,
                "weapon": "p250",
            },
        ]
    )
    round_ends = pd.DataFrame([{"total_rounds_played": 0, "winner": 3}])

    _a, _b, players = aggregate_match_metrics(player_info, pd.DataFrame(), hurts, round_ends)
    by_sid = {p.steam_id64: p for p in players}
    assert by_sid[p1].adr == 100.0


def test_process_queue_message_forwards_steam_gc_match_id_and_played_at(tmp_path: Path):
    from datetime import datetime, timezone

    demo_file = tmp_path / "gc_match.dem"
    demo_file.write_bytes(b"FAKE_DEMO")
    expected_dt = datetime(2026, 12, 10, 16, 30, 0, tzinfo=timezone.utc)
    captured = {}

    queue_payload = json.dumps(
        {
            "jobId": str(uuid4()),
            "userId": str(uuid4()),
            "steamId64": "76561198000000001",
            "tempFilePath": str(demo_file),
            "sourceType": 1,
            "requestedAtUtc": "2026-12-30T17:00:00Z",
            "matchId": "CS2-999888777",
            "playedAtUtc": "2026-12-10T16:30:00Z",
        }
    )

    def fake_extractor(raw_path: str, job_id=None, explicit_match_id=None, explicit_played_at_utc=None):
        captured["match_id"] = explicit_match_id
        captured["played_at"] = explicit_played_at_utc
        return IngestCallbackRequest(
            job_id=job_id,
            match_id=explicit_match_id or "FALLBACK",
            map_name="de_anubis",
            played_at_utc=explicit_played_at_utc,
            score_team_a=13,
            score_team_b=9,
            replay_status=ReplayStatus.PARSED,
            players=[],
        )

    async def fake_sender(_payload: IngestCallbackRequest, _: Settings):
        return {"ok": True}

    settings = Settings(demo_temp_dir=str(tmp_path), enable_redis_worker=False)
    result = asyncio.run(
        process_queue_message(queue_payload, settings, extractor=fake_extractor, sender=fake_sender)
    )

    assert captured["match_id"] == "CS2-999888777"
    assert captured["played_at"] == expected_dt
    assert result.match_id == "CS2-999888777"
    assert result.played_at_utc == expected_dt
