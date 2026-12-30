export type ReplayStatusCode = 1 | 2 | 3 | 4;

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface MatchSummary {
  id: string;
  matchId: string;
  mapName: string;
  playedAtUtc: string | null;
  scoreTeamA: number;
  scoreTeamB: number;
  replayStatus: string;
  playerCount: number;
}

export interface MatchPlayerStat {
  steamId64: string;
  userId: string | null;
  teamSide: string;
  wonMatch: boolean;
  kills: number;
  deaths: number;
  assists: number;
  adr: number;
  kast: number;
  entrySuccess: number;
  clutchWinrate: number;
  utilityDamage: number;
  flashAssists: number;
  headshotPercent: number;
  impactRating: number;
  dominantWeaponCategory: string;
  personaName?: string | null;
  avatarUrl?: string | null;
  firstKills?: number;
  firstDeaths?: number;
  tradeKills?: number;
  consistencyIndex?: number;
}

export interface MatchDetail {
  id: string;
  matchId: string;
  mapName: string;
  playedAtUtc: string | null;
  scoreTeamA: number;
  scoreTeamB: number;
  replayStatus: string;
  createdAtUtc: string;
  players: MatchPlayerStat[];
}

export interface PlayerMatchHistoryItem {
  matchRecordId: string;
  matchId: string;
  mapName: string;
  playedAtUtc: string | null;
  scoreTeamA: number;
  scoreTeamB: number;
  wonMatch: boolean;
  kills: number;
  deaths: number;
  assists: number;
  adr: number;
  kast: number;
  headshotPercent: number;
  impactRating: number;
  teamSide?: string;
  dominantWeaponCategory?: string;
}

export interface SampleDemoInfo {
  fileName: string;
  mapName: string;
  sizeMb: number;
  hasRadar: boolean;
}

export interface SampleDemosResponse {
  fromCache?: boolean;
  demos: SampleDemoInfo[];
}

export interface HeatmapEvent {
  round: number;
  attackerSteamId: string;
  attackerName: string;
  attackerSide: string;
  attackerX: number;
  attackerY: number;
  victimSteamId: string;
  victimName: string;
  victimSide: string;
  victimX: number;
  victimY: number;
  weapon: string;
  headshot: boolean;
  throughSmoke: boolean;
  noScope: boolean;
  blind: boolean;
  wallbang?: boolean;
  assistedFlash?: boolean;
  isOpening?: boolean;
}

export interface RoundTimelineItem {
  round: number;
  winner: string;
  reason: string;
  multiKills: { name: string; kills: number }[];
  ctEquip?: number | null;
  tEquip?: number | null;
  ctBuy?: string | null;
  tBuy?: string | null;
}

export interface EconomySummaryItem {
  buyType: string;
  rounds: number;
  wins: number;
  winRate: number;
}

export interface AimStatItem {
  name: string;
  shots: number;
  counterStrafePct: number;
  scopedPct: number | null;
  tradedDeathPct: number;
}

export interface ClutchTierItem {
  name: string;
  v1: string;
  v2: string;
  v3p: string;
  totalWon: number;
  totalAttempts: number;
}

export interface FlashStatItem {
  name: string;
  enemyBlindSec: number;
  enemyCount: number;
  teamBlindSec: number;
  teamCount: number;
}

export interface DuelPairItem {
  attackerName: string;
  victimName: string;
  kills: number;
  headshots: number;
}

export interface UtilityEventItem {
  type: "smoke" | "molotov" | "he" | "flash" | string;
  round: number;
  x: number;
  y: number;
  level?: "upper" | "lower";
}

export interface ReplayPlayerFrame {
  name: string;
  side: string;
  x: number;
  y: number;
  yaw: number;
  hp: number;
  alive: boolean;
  level?: "upper" | "lower";
}

export interface ReplayFrame {
  tick: number;
  sec: number;
  players: ReplayPlayerFrame[];
}

export interface ReplayKillEvent {
  tick: number;
  sec: number;
  attackerName: string;
  victimName: string;
  weapon: string;
  headshot: boolean;
  x: number;
  y: number;
}

export interface RoundReplayResponse {
  fromCache?: boolean;
  round: number;
  mapName: string;
  radarImageUrl: string | null;
  lowerRadarImageUrl: string | null;
  durationSec: number;
  frames: ReplayFrame[];
  kills: ReplayKillEvent[];
}

export interface DemoHeatmapResponse {
  fromCache?: boolean;
  sourceName: string;
  mapName: string;
  hasRadar: boolean;
  radarImageUrl: string | null;
  lowerRadarImageUrl?: string | null;
  totalKills: number;
  players: { steamId64: string; name: string }[];
  topWeapons: { weapon: string; kills: number }[];
  roundTimeline?: RoundTimelineItem[];
  economySummary?: EconomySummaryItem[];
  aimStats?: AimStatItem[];
  clutchSummary?: ClutchTierItem[];
  flashStats?: FlashStatItem[];
  topDuels?: DuelPairItem[];
  utilityEvents?: UtilityEventItem[];
  events: (HeatmapEvent & { level?: "upper" | "lower" })[];
}

export interface PlayerCareer {
  steamId64: string;
  userId: string | null;
  matchesCount: number;
  ema5Adr: number;
  ema5Kast: number;
  ema5EntrySuccess: number;
  ema5UtilityDamage: number;
  ema5ClutchWinrate: number;
  ema5FlashAssists: number;
  ema5HeadshotPercent: number;
  fcmMembershipJson: string | null;
  dominantTacticalRole: string | null;
  dominantWeaponRole: string | null;
  updatedAtUtc: string;
  personaName?: string | null;
  avatarUrl?: string | null;
}

export interface IngestJobResponse {
  jobId: string;
  steamId64: string;
  status: string;
  queuedInRedis: boolean;
  message: string;
}

export interface MatchQuery {
  search?: string;
  mapName?: string;
  replayStatus?: string;
  fromUtc?: string;
  toUtc?: string;
  sortBy?: string;
  sortDirection?: "asc" | "desc";
  page?: number;
  pageSize?: number;
}

export interface ResearchSummaryRow {
  [key: string]: string | number | null;
}

export interface ResearchSummaryResponse {
  fromCache?: boolean;
  fcmVsKmeans: ResearchSummaryRow[];
  anfisVsMlpSummary: ResearchSummaryRow[];
  anfisVsMlpFolds: ResearchSummaryRow[];
  anfisRulesCsds: string[];
  bundlesLoaded: Record<string, boolean>;
}

export interface ResearchPcaPoint {
  pc1: number;
  pc2: number;
  pc3: number;
  cluster: number;
  maxMem: number;
  source: string;
}

export interface ResearchPcaCentroid {
  cluster: number;
  roleName: string;
  count: number;
  pc1: number;
  pc2: number;
  pc3: number;
}

export interface ResearchFcmPcaResponse {
  fromCache?: boolean;
  dataset: string;
  k: number;
  m: number;
  totalSamples: number;
  sampledPoints: number;
  nIter: number;
  converged: boolean;
  timeMs: number;
  pc: number;
  pe: number;
  xb: number;
  wcss: number;
  silhouette: number;
  minCluster: number;
  evr: number[];
  features: string[];
  loadings: Record<string, number[]>;
  points: ResearchPcaPoint[];
  centroids: ResearchPcaCentroid[];
}

export interface FuzzySynergyRequest {
  adrAvg: number;
  kastAvg: number;
  adrStd: number;
  assistsPerRound: number;
}

export interface FuzzySynergyResponse {
  predictedRoundWinShare: number;
  topRules: string[];
  modelName: string;
}
