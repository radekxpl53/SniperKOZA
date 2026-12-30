from fastapi.testclient import TestClient

from app.main import app, worker


def test_research_summary_endpoint(monkeypatch):
    monkeypatch.setattr(worker._settings, "enable_redis_worker", False)
    with TestClient(app) as client:
        response = client.get("/api/fuzzy/research/summary")

    assert response.status_code == 200
    body = response.json()
    assert len(body["fcmVsKmeans"]) > 0
    assert len(body["anfisVsMlpSummary"]) > 0
    assert len(body["anfisRulesCsds"]) == 16
    assert body["bundlesLoaded"]["anfisArchive2"] is True
    assert body["bundlesLoaded"]["fcmK8"] is True


def test_research_fcm_pca_endpoint(monkeypatch):
    monkeypatch.setattr(worker._settings, "enable_redis_worker", False)
    with TestClient(app) as client:
        response = client.post(
            "/api/fuzzy/research/fcm-pca",
            json={"k": 4, "m": 1.25, "dataset": "csds_clean+own", "maxPoints": 200},
        )

    assert response.status_code == 200
    body = response.json()
    assert body["k"] == 4
    assert len(body["evr"]) == 3
    assert len(body["points"]) == 200
    assert len(body["centroids"]) == 4
    assert body["xb"] > 0.0


def test_research_fcm_pca_rejects_invalid_params(monkeypatch):
    monkeypatch.setattr(worker._settings, "enable_redis_worker", False)
    with TestClient(app) as client:
        bad_k = client.post("/api/fuzzy/research/fcm-pca", json={"k": 1, "m": 1.25})
        bad_m = client.post("/api/fuzzy/research/fcm-pca", json={"k": 4, "m": 2.0})
        bad_ds = client.post("/api/fuzzy/research/fcm-pca", json={"k": 4, "m": 1.25, "dataset": "nope"})

    assert bad_k.status_code == 422
    assert bad_m.status_code == 422
    assert bad_ds.status_code == 422
