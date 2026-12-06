from datetime import datetime
from enum import IntEnum
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator


class IngestSourceType(IntEnum):
    STEAM_GC = 1
    MANUAL_UPLOAD = 2


class ReplayStatus(IntEnum):
    PENDING = 1
    PARSED = 2
    EXPIRED_REPLAY = 3
    FAILED = 4


class DemoParseQueueMessage(BaseModel):
    """zadanie parsowania pliku .dem wysylane z .NET przez Redisa."""

    model_config = ConfigDict(populate_by_name=True)

    job_id: UUID = Field(alias="jobId")
    user_id: UUID = Field(alias="userId")
    steam_id64: str = Field(alias="steamId64")
    temp_file_path: str = Field(alias="tempFilePath")
    source_type: IngestSourceType = Field(alias="sourceType")
    requested_at_utc: datetime = Field(alias="requestedAtUtc")

    @field_validator("source_type", mode="before")
    @classmethod
    def parse_source_type(cls, value: object) -> object:
        if isinstance(value, str):
            normalized = value.strip().lower()
            if normalized in {"steamgc", "steam_gc", "1"}:
                return IngestSourceType.STEAM_GC
            if normalized in {"manualupload", "manual_upload", "2"}:
                return IngestSourceType.MANUAL_UPLOAD
        return value


class IngestCallbackPlayerDto(BaseModel):
    """statystyki pojedynczego gracza zwracane do endpointu callback w .NET."""

    model_config = ConfigDict(populate_by_name=True)

    steam_id64: str = Field(alias="steamId64")
    team_side: str = Field(alias="teamSide")
    won_match: bool = Field(alias="wonMatch")
    kills: int
    deaths: int
    assists: int
    adr: float
    kast: float
    entry_success: float = Field(alias="entrySuccess")
    first_kills: int = Field(alias="firstKills")
    first_deaths: int = Field(alias="firstDeaths")
    trade_kills: int = Field(alias="tradeKills")
    clutch_winrate: float = Field(alias="clutchWinrate")
    utility_damage: float = Field(alias="utilityDamage")
    flash_assists: float = Field(alias="flashAssists")
    headshot_percent: float = Field(alias="headshotPercent")
    impact_rating: float = Field(alias="impactRating")
    consistency_index: float = Field(alias="consistencyIndex")
    dominant_weapon_category: str = Field(alias="dominantWeaponCategory")


class IngestCallbackRequest(BaseModel):
    """pelny payload callbacka zgodny z IngestCallbackRequest w SniperKOZA.Modules.Matches."""

    model_config = ConfigDict(populate_by_name=True)

    job_id: UUID | None = Field(default=None, alias="jobId")
    match_id: str = Field(alias="matchId")
    map_name: str = Field(alias="mapName")
    played_at_utc: datetime | None = Field(default=None, alias="playedAtUtc")
    score_team_a: int = Field(default=0, alias="scoreTeamA")
    score_team_b: int = Field(default=0, alias="scoreTeamB")
    replay_status: ReplayStatus = Field(alias="replayStatus")
    error_message: str | None = Field(default=None, alias="errorMessage")
    players: list[IngestCallbackPlayerDto] = Field(default_factory=list)


class IngestCallbackResponse(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    match_id: str = Field(alias="matchId")
    already_processed: bool = Field(alias="alreadyProcessed")
    players_updated: int = Field(alias="playersUpdated")


class HealthResponse(BaseModel):
    status: str
    service: str
    redis_queue: str = Field(alias="redisQueue")
    demo_temp_dir: str = Field(alias="demoTempDir")
    timestamp_utc: datetime = Field(alias="timestampUtc")

    model_config = ConfigDict(populate_by_name=True)
