import asyncio
from contextlib import asynccontextmanager
from datetime import datetime, timezone
from pathlib import Path
import shutil
import tempfile

from fastapi import FastAPI, File, HTTPException, UploadFile

from app.config import get_settings
from app.fuzzy.service import FuzzyServiceState
from app.parser.decompressor import DemoFileError
from app.parser.demo_extractor import extract_match_from_demo
from app.schemas import (
    HealthResponse,
    IngestCallbackRequest,
    PlayerProfileRequest,
    PlayerProfileResponse,
    SquadSynergyRequest,
    SquadSynergyResponse,
)
from app.worker.redis_consumer import RedisDemoWorker

settings = get_settings()
worker = RedisDemoWorker(settings)
fuzzy_state = FuzzyServiceState()


@asynccontextmanager
async def lifespan(_: FastAPI):
    fuzzy_state.load()
    await worker.start()
    try:
        yield
    finally:
        await worker.stop()


app = FastAPI(
    title="SniperKOZA Parser & Fuzzy AI Service",
    version="0.1.0",
    description="Mikroserwis Python FastAPI do parsowania plikow .dem CS2 oraz modulow rozmytych FCM i ANFIS (TSK).",
    lifespan=lifespan,
)


@app.get("/health", response_model=HealthResponse, tags=["Health"])
@app.get("/api/parser/health", response_model=HealthResponse, tags=["Health"])
def health_check() -> HealthResponse:
    """zwraca podstawowy status uslugi oraz konfiguracje kolejki i katalogu dem."""
    return HealthResponse(
        status="ok",
        service=settings.service_name,
        redis_queue=settings.demo_parse_queue,
        demo_temp_dir=settings.demo_temp_dir,
        timestamp_utc=datetime.now(timezone.utc),
    )


@app.post("/api/parser/parse-file", response_model=IngestCallbackRequest, tags=["Parser"])
async def parse_uploaded_demo(file: UploadFile = File(...)) -> IngestCallbackRequest:
    """parsuje recznie wyslany plik .dem lub .dem.bz2 bez kolejki (do diagnostyki w Swaggerze)."""
    filename = (file.filename or "").strip()
    lower_name = filename.lower()
    if not (lower_name.endswith(".dem") or lower_name.endswith(".dem.bz2")):
        raise HTTPException(status_code=422, detail="Dozwolone sa wylacznie pliki .dem oraz .dem.bz2.")

    suffix = ".dem.bz2" if lower_name.endswith(".dem.bz2") else ".dem"
    tmp = tempfile.NamedTemporaryFile(prefix="upload_", suffix=suffix, delete=False)
    tmp_path = Path(tmp.name)
    tmp.close()

    try:
        with tmp_path.open("wb") as dst:
            shutil.copyfileobj(file.file, dst)

        if tmp_path.stat().st_size == 0:
            raise HTTPException(status_code=422, detail="Przeslany plik demo jest pusty.")

        return await asyncio.to_thread(extract_match_from_demo, str(tmp_path))
    except DemoFileError as exc:
        raise HTTPException(status_code=422, detail=str(exc)) from exc
    finally:
        await file.close()
        tmp_path.unlink(missing_ok=True)


@app.post("/api/fuzzy/synergy", response_model=SquadSynergyResponse, tags=["Fuzzy AI"])
def predict_squad_synergy(payload: SquadSynergyRequest) -> SquadSynergyResponse:
    try:
        score, top_rules, model_name = fuzzy_state.predict_synergy(
            [
                payload.adr_avg,
                payload.kast_avg,
                payload.adr_std,
                payload.assists_per_round,
            ]
        )
    except RuntimeError as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc

    return SquadSynergyResponse(
        predicted_round_win_share=score,
        top_rules=top_rules,
        model_name=model_name,
    )


@app.post("/api/fuzzy/profile", response_model=PlayerProfileResponse, tags=["Fuzzy AI"])
def profile_player_fcm(payload: PlayerProfileRequest) -> PlayerProfileResponse:
    try:
        memberships, dominant_role, is_flex, weapon_style = fuzzy_state.profile_player(
            [
                payload.adr,
                payload.kast,
                payload.entry_success,
                payload.utility_damage,
                payload.clutch_winrate,
                payload.flash_assists,
                payload.headshot_percent,
            ],
            dominant_weapon_category=payload.dominant_weapon_category,
        )
    except RuntimeError as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc

    return PlayerProfileResponse(
        memberships=memberships,
        dominant_role=dominant_role,
        is_flex=is_flex,
        weapon_style=weapon_style,
    )

