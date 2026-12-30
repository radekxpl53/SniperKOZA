from datetime import datetime, timezone
from pathlib import Path
from uuid import UUID

import pandas as pd
from demoparser2 import DemoParser

from app.parser.decompressor import (
    DemoFileError,
    compute_file_match_id,
    prepare_dem_file,
    validate_demo_file,
)
from app.parser.metrics_aggregator import aggregate_match_metrics
from app.schemas import IngestCallbackRequest, ReplayStatus


def extract_match_from_demo(
    raw_file_path: str,
    job_id: UUID | None = None,
    explicit_match_id: str | None = None,
    explicit_played_at_utc: datetime | None = None,
) -> IngestCallbackRequest:
    """parsuje plik .dem lub .dem.bz2 i buduje callback gotowy dla backendu .NET."""
    source_path = validate_demo_file(raw_file_path)
    match_id = (explicit_match_id or compute_file_match_id(source_path))[:64]
    played_at = (
        explicit_played_at_utc
        if explicit_played_at_utc is not None
        else datetime.fromtimestamp(source_path.stat().st_mtime, tz=timezone.utc)
    )

    dem_path, should_cleanup = prepare_dem_file(source_path)
    try:
        parser = DemoParser(str(dem_path))
        header = parser.parse_header() or {}
        raw_map = str(header.get("map_name") or "unknown").strip() or "unknown"
        map_name = raw_map[:64]

        player_info_df = _safe_parse_player_info(parser)
        events_map = _safe_parse_events(
            parser,
            ["player_death", "player_hurt", "round_end"],
            player=["team_num"],
            other=["total_rounds_played", "is_warmup_period"],
        )

        deaths_df = events_map.get("player_death", pd.DataFrame())
        hurts_df = events_map.get("player_hurt", pd.DataFrame())
        round_ends_df = events_map.get("round_end", pd.DataFrame())

        score_a, score_b, players = aggregate_match_metrics(
            player_info_df=player_info_df,
            deaths_df=deaths_df,
            hurts_df=hurts_df,
            round_ends_df=round_ends_df,
        )

        if not players:
            return IngestCallbackRequest(
                job_id=job_id,
                match_id=match_id,
                map_name=map_name,
                played_at_utc=played_at,
                score_team_a=score_a,
                score_team_b=score_b,
                replay_status=ReplayStatus.FAILED,
                error_message="Nie znaleziono graczy ani statystyk w pliku demo.",
                players=[],
            )

        return IngestCallbackRequest(
            job_id=job_id,
            match_id=match_id,
            map_name=map_name,
            played_at_utc=played_at,
            score_team_a=score_a,
            score_team_b=score_b,
            replay_status=ReplayStatus.PARSED,
            error_message=None,
            players=players,
        )
    except DemoFileError:
        raise
    except Exception as exc:
        return IngestCallbackRequest(
            job_id=job_id,
            match_id=match_id,
            map_name="unknown",
            played_at_utc=played_at,
            score_team_a=0,
            score_team_b=0,
            replay_status=ReplayStatus.FAILED,
            error_message=f"Blad demoparser2: {exc}"[:1000],
            players=[],
        )
    finally:
        if should_cleanup:
            Path(dem_path).unlink(missing_ok=True)


def _safe_parse_player_info(parser: DemoParser) -> pd.DataFrame:
    try:
        return parser.parse_player_info()
    except Exception:
        return pd.DataFrame()


def _safe_parse_events(
    parser: DemoParser,
    event_names: list[str],
    player: list[str],
    other: list[str],
) -> dict[str, pd.DataFrame]:
    try:
        parsed = parser.parse_events(event_names, player=player, other=other)
        return {name: df for name, df in parsed}
    except Exception:
        # fallback pojedynczy gdyby jedno ze zdarzen nie wystapilo w starszym demie
        result: dict[str, pd.DataFrame] = {}
        for name in event_names:
            try:
                result[name] = parser.parse_event(name, player=player, other=other)
            except Exception:
                result[name] = pd.DataFrame()
        return result
