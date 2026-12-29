from fastapi.testclient import TestClient

from app.main import app, worker


def test_fuzzy_synergy_endpoint(monkeypatch):
    monkeypatch.setattr(worker._settings, "enable_redis_worker", False)
    with TestClient(app) as client:
        response = client.post(
            "/api/fuzzy/synergy",
            json={
                "adrAvg": 82.5,
                "kastAvg": 74.0,
                "adrStd": 14.2,
                "assistsPerRound": 0.24,
            },
        )

    assert response.status_code == 200
    body = response.json()
    assert 0.0 <= body["predictedRoundWinShare"] <= 1.0
    assert len(body["topRules"]) == 3
    assert body["modelName"] == "anfis-tsk-archive2"


def test_fuzzy_profile_endpoint(monkeypatch):
    monkeypatch.setattr(worker._settings, "enable_redis_worker", False)
    with TestClient(app) as client:
        response = client.post(
            "/api/fuzzy/profile",
            json={
                "adr": 96.0,
                "kast": 79.0,
                "entrySuccess": 68.0,
                "utilityDamage": 4.2,
                "clutchWinrate": 12.0,
                "flashAssists": 0.02,
                "headshotPercent": 48.0,
                "dominantWeaponCategory": "Rifle",
            },
        )

    assert response.status_code == 200
    body = response.json()
    assert len(body["memberships"]) == 8
    assert abs(sum(body["memberships"].values()) - 1.0) < 1e-2
    assert isinstance(body["dominantRole"], str)
    assert isinstance(body["isFlex"], bool)
    assert body["weaponStyle"] == "Rifler"


def test_fuzzy_endpoints_reject_out_of_range_values(monkeypatch):
    monkeypatch.setattr(worker._settings, "enable_redis_worker", False)
    with TestClient(app) as client:
        bad_synergy = client.post(
            "/api/fuzzy/synergy",
            json={
                "adrAvg": -5.0,
                "kastAvg": 120.0,
                "adrStd": 10.0,
                "assistsPerRound": 0.2,
            },
        )
        bad_profile = client.post(
            "/api/fuzzy/profile",
            json={
                "adr": 80.0,
                "kast": 105.0,
                "entrySuccess": 50.0,
                "utilityDamage": 3.0,
                "clutchWinrate": 10.0,
                "flashAssists": 0.02,
                "headshotPercent": 45.0,
                "dominantWeaponCategory": "",
            },
        )

    assert bad_synergy.status_code == 422
    assert bad_profile.status_code == 422
