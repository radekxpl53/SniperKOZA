import { apiRequest } from "./apiClient";
import type { AdminUser, AdminUsersPage, IngestJobsPage } from "../types/adminSquads";

export function fetchAdminUsers(
  accessToken: string,
  params: { search?: string; role?: string; isActive?: string; sortBy?: string; sortDirection?: string; page?: number; pageSize?: number }
) {
  const qs = new URLSearchParams();
  if (params.search) qs.set("search", params.search);
  if (params.role) qs.set("role", params.role);
  if (params.isActive === "true" || params.isActive === "false") qs.set("isActive", params.isActive);
  if (params.sortBy) qs.set("sortBy", params.sortBy);
  if (params.sortDirection) qs.set("sortDirection", params.sortDirection);
  qs.set("page", String(params.page ?? 1));
  qs.set("pageSize", String(params.pageSize ?? 10));

  return apiRequest<AdminUsersPage>(`/api/admin/users?${qs.toString()}`, { accessToken });
}

export function createAdminUser(
  accessToken: string,
  payload: { email: string; password: string; role: string; isActive: boolean }
) {
  return apiRequest<AdminUser>("/api/admin/users", {
    method: "POST",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function updateAdminUser(
  accessToken: string,
  userId: string,
  payload: { role?: string; isActive?: boolean; newPassword?: string }
) {
  return apiRequest<AdminUser>(`/api/admin/users/${userId}`, {
    method: "PUT",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function deleteAdminUser(accessToken: string, userId: string) {
  return apiRequest<void>(`/api/admin/users/${userId}`, {
    method: "DELETE",
    accessToken
  });
}

export function moderateUserAvatar(accessToken: string, userId: string) {
  return apiRequest<void>(`/api/admin/users/${userId}/avatar`, {
    method: "DELETE",
    accessToken
  });
}

export function fetchIngestJobs(
  accessToken: string,
  params: { status?: string; search?: string; page?: number; pageSize?: number }
) {
  const qs = new URLSearchParams();
  if (params.status) qs.set("status", params.status);
  if (params.search) qs.set("search", params.search);
  qs.set("page", String(params.page ?? 1));
  qs.set("pageSize", String(params.pageSize ?? 10));

  return apiRequest<IngestJobsPage>(`/api/admin/ingest-jobs?${qs.toString()}`, { accessToken });
}
