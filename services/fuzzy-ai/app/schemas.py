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
    match_id: str | None = Field(default=None, alias="matchId")
    played_at_utc: datetime | None = Field(default=None, alias="playedAtUtc")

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


class SquadSynergyRequest(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    adr_avg: float = Field(alias="adrAvg", ge=0.0)
    kast_avg: float = Field(alias="kastAvg", ge=0.0, le=100.0)
    adr_std: float = Field(alias="adrStd", ge=0.0)
    assists_per_round: float = Field(alias="assistsPerRound", ge=0.0, le=5.0)


class SquadSynergyResponse(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    predicted_round_win_share: float = Field(alias="predictedRoundWinShare")
    top_rules: list[str] = Field(alias="topRules")
    model_name: str = Field(alias="modelName")


class PlayerProfileRequest(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    adr: float = Field(ge=0.0)
    kast: float = Field(ge=0.0, le=100.0)
    entry_success: float = Field(alias="entrySuccess", ge=0.0, le=100.0)
    utility_damage: float = Field(alias="utilityDamage", ge=0.0)
    clutch_winrate: float = Field(alias="clutchWinrate", ge=0.0, le=100.0)
    flash_assists: float = Field(alias="flashAssists", ge=0.0)
    headshot_percent: float = Field(alias="headshotPercent", ge=0.0, le=100.0)
    dominant_weapon_category: str = Field(alias="dominantWeaponCategory", min_length=1)


class PlayerProfileResponse(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    memberships: dict[str, float]
    dominant_role: str = Field(alias="dominantRole")
    is_flex: bool = Field(alias="isFlex")
    weapon_style: str = Field(alias="weaponStyle")


class ResearchFcmPcaRequest(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    k: int = Field(ge=2, le=10)
    m: float = Field(gt=1.0, le=1.70)
    dataset: str = Field(default="csds_clean+own", min_length=1)
    max_points: int = Field(default=1000, ge=100, le=2000, alias="maxPoints")


class ResearchPcaPoint(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    pc1: float
    pc2: float
    pc3: float
    cluster: int
    max_mem: float = Field(alias="maxMem")
    source: str


class ResearchPcaCentroid(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    cluster: int
    role_name: str = Field(alias="roleName")
    count: int
    pc1: float
    pc2: float
    pc3: float


class ResearchFcmPcaResponse(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    dataset: str
    k: int
    m: float
    total_samples: int = Field(alias="totalSamples")
    sampled_points: int = Field(alias="sampledPoints")
    n_iter: int = Field(alias="nIter")
    converged: bool
    time_ms: float = Field(alias="timeMs")
    pc: float
    pe: float
    xb: float
    wcss: float
    silhouette: float
    min_cluster: int = Field(alias="minCluster")
    evr: list[float]
    features: list[str]
    loadings: dict[str, list[float]]
    points: list[ResearchPcaPoint]
    centroids: list[ResearchPcaCentroid]


class ResearchSummaryResponse(BaseModel):
    model_config = ConfigDict(populate_by_name=True)

    fcm_vs_kmeans: list[dict[str, object]] = Field(alias="fcmVsKmeans")
    anfis_vs_mlp_summary: list[dict[str, object]] = Field(alias="anfisVsMlpSummary")
    anfis_vs_mlp_folds: list[dict[str, object]] = Field(alias="anfisVsMlpFolds")
    anfis_rules_csds: list[str] = Field(alias="anfisRulesCsds")
    bundles_loaded: dict[str, bool] = Field(alias="bundlesLoaded")

