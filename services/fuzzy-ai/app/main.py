from datetime import datetime, timezone

from fastapi import FastAPI

from app.config import get_settings
from app.schemas import HealthResponse

settings = get_settings()

app = FastAPI(
    title="SniperKOZA Parser & Fuzzy AI Service",
    version="0.1.0",
    description="Mikroserwis Python FastAPI do parsowania plikow .dem CS2 oraz przyszlych modulow rozmytych.",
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
