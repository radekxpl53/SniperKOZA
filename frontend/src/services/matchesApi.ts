import { apiRequest } from "./apiClient";
import type {
  DemoHeatmapResponse,
  FuzzySynergyRequest,
  FuzzySynergyResponse,
  IngestJobResponse,
  MatchDetail,
  MatchQuery,
  MatchSummary,
  PagedResult,
  PlayerCareer,
  PlayerMatchHistoryItem,
  ResearchFcmPcaResponse,
  ResearchSummaryResponse,
  RoundReplayResponse,
  SampleDemosResponse
} from "../types/matches";

function buildQuery(params: MatchQuery): string {
  const qs = new URLSearchParams();
  if (params.search?.trim()) qs.set("search", params.search.trim());
  if (params.mapName?.trim()) qs.set("mapName", params.mapName.trim());
  if (params.replayStatus?.trim()) qs.set("replayStatus", params.replayStatus.trim());
  if (params.fromUtc?.trim()) qs.set("fromUtc", params.fromUtc.trim());
  if (params.toUtc?.trim()) qs.set("toUtc", params.toUtc.trim());
  if (params.sortBy) qs.set("sortBy", params.sortBy);
  if (params.sortDirection) qs.set("sortDirection", params.sortDirection);
  if (params.page) qs.set("page", String(params.page));
  if (params.pageSize) qs.set("pageSize", String(params.pageSize));
  const raw = qs.toString();
  return raw ? `?${raw}` : "";
}

export function fetchMatches(query: MatchQuery): Promise<PagedResult<MatchSummary>> {
  return apiRequest<PagedResult<MatchSummary>>(`/api/matches${buildQuery(query)}`);
}

export function fetchMatchDetail(id: string): Promise<MatchDetail> {
  return apiRequest<MatchDetail>(`/api/matches/${encodeURIComponent(id)}`);
}

export function deleteMatch(id: string, accessToken?: string | null): Promise<void> {
  return apiRequest<void>(`/api/matches/${encodeURIComponent(id)}`, {
    method: "DELETE",
    accessToken
  });
}

export function seedMatches(count = 35): Promise<{ insertedMatches: number }> {
  return apiRequest<{ insertedMatches: number }>(`/api/matches/seed?count=${count}`, {
    method: "POST"
  });
}

export function triggerSteamSync(
  accessToken?: string | null,
  devUserId?: string
): Promise<IngestJobResponse> {
  const suffix = devUserId?.trim() ? `?devUserId=${encodeURIComponent(devUserId.trim())}` : "";
  return apiRequest<IngestJobResponse>(`/api/matches/ingest/sync${suffix}`, {
    method: "POST",
    accessToken
  });
}

export function uploadDemoFile(
  steamId64: string,
  file: File,
  accessToken?: string | null,
  devUserId?: string,
  playedAtUtc?: string
): Promise<IngestJobResponse> {
  const form = new FormData();
  form.append("steamId64", steamId64.trim());
  form.append("file", file);
  if (playedAtUtc) {
    form.append("playedAtUtc", playedAtUtc);
  }
  const suffix = devUserId?.trim() ? `?devUserId=${encodeURIComponent(devUserId.trim())}` : "";
  return apiRequest<IngestJobResponse>(`/api/matches/ingest/upload${suffix}`, {
    method: "POST",
    body: form,
    accessToken
  });
}

export function fetchSampleDemos(): Promise<SampleDemosResponse> {
  return apiRequest<SampleDemosResponse>("/api/research/sample-demos");
}

export function fetchSampleDemoHeatmap(fileName: string): Promise<DemoHeatmapResponse> {
  return apiRequest<DemoHeatmapResponse>(
    `/api/research/sample-demos/${encodeURIComponent(fileName)}/heatmap`
  );
}

export function fetchSampleDemoRoundReplay(
  fileName: string,
  roundNum: number
): Promise<RoundReplayResponse> {
  return apiRequest<RoundReplayResponse>(
    `/api/research/sample-demos/${encodeURIComponent(fileName)}/rounds/${roundNum}/replay`
  );
}

export function fetchPlayerMatches(
  steamId64: string,
  query: MatchQuery
): Promise<PagedResult<PlayerMatchHistoryItem>> {
  return apiRequest<PagedResult<PlayerMatchHistoryItem>>(
    `/api/players/${encodeURIComponent(steamId64.trim())}/matches${buildQuery(query)}`
  );
}

export function fetchPlayerCareer(steamId64: string): Promise<PlayerCareer> {
  return apiRequest<PlayerCareer>(`/api/players/${encodeURIComponent(steamId64.trim())}/career`);
}

export function recomputePlayerFcm(steamId64: string): Promise<PlayerCareer> {
  return apiRequest<PlayerCareer>(
    `/api/players/${encodeURIComponent(steamId64.trim())}/career/recompute-fcm`,
    { method: "POST" }
  );
}

export function fetchResearchSummary(): Promise<ResearchSummaryResponse> {
  return apiRequest<ResearchSummaryResponse>("/api/research/summary");
}

export function runResearchFcmPca(payload: {
  k: number;
  m: number;
  dataset: string;
  maxPoints?: number;
}): Promise<ResearchFcmPcaResponse> {
  return apiRequest<ResearchFcmPcaResponse>("/api/research/fcm-pca", {
    method: "POST",
    body: JSON.stringify(payload)
  });
}

export function predictResearchSynergy(
  payload: FuzzySynergyRequest
): Promise<FuzzySynergyResponse> {
  return apiRequest<FuzzySynergyResponse>("/api/research/synergy", {
    method: "POST",
    body: JSON.stringify(payload)
  });
}
