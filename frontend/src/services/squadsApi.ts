import { apiRequest } from "./apiClient";
import type { Squad, SquadMember } from "../types/adminSquads";

export function fetchSquads() {
  return apiRequest<Squad[]>("/api/squads");
}

export function createSquad(
  accessToken: string,
  payload: {
    name: string;
    tag?: string;
    description?: string;
    targetRank?: string;
    captainDisplayName?: string;
    captainRole?: string;
  }
) {
  return apiRequest<Squad>("/api/squads", {
    method: "POST",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function updateSquad(
  accessToken: string,
  squadId: string,
  payload: { name?: string; tag?: string; description?: string; targetRank?: string }
) {
  return apiRequest<Squad>(`/api/squads/${squadId}`, {
    method: "PUT",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function deleteSquad(accessToken: string, squadId: string) {
  return apiRequest<void>(`/api/squads/${squadId}`, {
    method: "DELETE",
    accessToken
  });
}

export function addSquadMember(
  accessToken: string,
  squadId: string,
  payload: { userId: string; displayName: string; tacticalRole: string }
) {
  return apiRequest<SquadMember>(`/api/squads/${squadId}/members`, {
    method: "POST",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function updateSquadMember(
  accessToken: string,
  squadId: string,
  memberId: string,
  payload: { displayName?: string; tacticalRole: string }
) {
  return apiRequest<SquadMember>(`/api/squads/${squadId}/members/${memberId}`, {
    method: "PUT",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function removeSquadMember(accessToken: string, squadId: string, memberId: string) {
  return apiRequest<void>(`/api/squads/${squadId}/members/${memberId}`, {
    method: "DELETE",
    accessToken
  });
}

export function uploadSquadLogo(accessToken: string, squadId: string, file: File) {
  const formData = new FormData();
  formData.append("file", file);
  return apiRequest<{ logoUrl: string }>(`/api/squads/${squadId}/logo`, {
    method: "POST",
    accessToken,
    body: formData
  });
}

export function deleteSquadLogo(accessToken: string, squadId: string) {
  return apiRequest<void>(`/api/squads/${squadId}/logo`, {
    method: "DELETE",
    accessToken
  });
}
