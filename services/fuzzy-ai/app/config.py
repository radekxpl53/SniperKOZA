from functools import lru_cache
from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    """konfiguracja mikroserwisu parsera dem i kolejki Redis."""

    service_name: str = "sniperkoza-fuzzy-ai"
    redis_host: str = Field(default="localhost", alias="REDIS_HOST")
    redis_port: int = Field(default=6379, alias="REDIS_PORT")
    redis_password: str | None = Field(default=None, alias="REDIS_PASSWORD")
    demo_parse_queue: str = Field(default="queue:demo_parse", alias="DEMO_PARSE_QUEUE")
    backend_callback_url: str = Field(
        default="http://localhost:8080/api/matches/ingest/callback",
        alias="BACKEND_CALLBACK_URL",
    )
    demo_temp_dir: str = Field(default="/tmp/demos", alias="DEMO_TEMP_DIR")
    callback_timeout_seconds: float = 15.0
    worker_poll_timeout_seconds: int = 2
    enable_redis_worker: bool = Field(default=True, alias="ENABLE_REDIS_WORKER")

    model_config = SettingsConfigDict(
        populate_by_name=True,
        extra="ignore",
    )

    @property
    def redis_url(self) -> str:
        password = self.redis_password.strip() if self.redis_password else ""
        if password:
            return f"redis://:{password}@{self.redis_host}:{self.redis_port}/0"
        return f"redis://{self.redis_host}:{self.redis_port}/0"


@lru_cache
def get_settings() -> Settings:
    return Settings()
