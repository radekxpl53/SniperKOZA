import { apiRequest } from "./apiClient";
import type {
  AuthResponse,
  PasswordResetResponse,
  SteamLinkStatus,
  TotpSetupResponse,
  UserProfile
} from "../types/auth";

export const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:8080";

export function registerAccount(payload: { email: string; password: string; role: string }) {
  return apiRequest<AuthResponse>("/api/identity/register", {
    method: "POST",
    body: JSON.stringify(payload)
  });
}

export function loginAccount(payload: { email: string; password: string }) {
  return apiRequest<AuthResponse>("/api/identity/login", {
    method: "POST",
    body: JSON.stringify(payload)
  });
}

export function verifyLoginTotp(payload: { challengeToken: string; code: string }) {
  return apiRequest<AuthResponse>("/api/identity/login/totp", {
    method: "POST",
    body: JSON.stringify(payload)
  });
}

export function refreshSession() {
  return apiRequest<AuthResponse>("/api/identity/refresh", {
    method: "POST"
  });
}

export function logoutSession() {
  return apiRequest<void>("/api/identity/logout", {
    method: "POST"
  });
}

export function requestPasswordReset(email: string) {
  return apiRequest<PasswordResetResponse>("/api/identity/password-reset/request", {
    method: "POST",
    body: JSON.stringify({ email })
  });
}

export function confirmPasswordReset(payload: { token: string; newPassword: string }) {
  return apiRequest<{ message: string }>("/api/identity/password-reset/confirm", {
    method: "POST",
    body: JSON.stringify(payload)
  });
}

export function fetchProfile(accessToken: string) {
  return apiRequest<UserProfile>("/api/identity/profile", {
    accessToken
  });
}

export function updateProfile(
  accessToken: string,
  payload: { email?: string; currentPassword?: string; newPassword?: string }
) {
  return apiRequest<UserProfile>("/api/identity/profile", {
    method: "PUT",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function setupTotp(accessToken: string) {
  return apiRequest<TotpSetupResponse>("/api/identity/totp/setup", {
    method: "POST",
    accessToken
  });
}

export function confirmTotp(accessToken: string, code: string) {
  return apiRequest<UserProfile>("/api/identity/totp/confirm", {
    method: "POST",
    accessToken,
    body: JSON.stringify({ code })
  });
}

export function disableTotp(accessToken: string, code: string) {
  return apiRequest<UserProfile>("/api/identity/totp", {
    method: "DELETE",
    accessToken,
    body: JSON.stringify({ code })
  });
}

export function uploadAvatar(accessToken: string, file: File) {
  const formData = new FormData();
  formData.append("file", file);
  return apiRequest<{ avatarUrl: string }>("/api/identity/profile/avatar", {
    method: "POST",
    accessToken,
    body: formData
  });
}

export function deleteAvatar(accessToken: string) {
  return apiRequest<void>("/api/identity/profile/avatar", {
    method: "DELETE",
    accessToken
  });
}

export function fetchSteamLink(accessToken: string) {
  return apiRequest<SteamLinkStatus>("/api/identity/steam-link", {
    accessToken
  });
}

export function upsertSteamLink(
  accessToken: string,
  payload: { steamId64: string; authCode: string; knownSharecode?: string }
) {
  return apiRequest<SteamLinkStatus>("/api/identity/steam-link", {
    method: "PUT",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function deleteSteamLink(accessToken: string) {
  return apiRequest<void>("/api/identity/steam-link", {
    method: "DELETE",
    accessToken
  });
}
