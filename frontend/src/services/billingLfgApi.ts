import { apiRequest } from "./apiClient";
import type {
  ActiveAddon,
  AddonCatalogItem,
  AddonType,
  LfgMatchmakingResponse,
  LfgPost,
  PagedResult,
  PurchaseAddonResponse,
  Wallet,
  WalletTransaction
} from "../types/billingLfg";

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:8080";

export interface LfgQueryParams {
  page?: number;
  pageSize?: number;
  sortBy?: string;
  sortDirection?: "asc" | "desc";
  desiredRole?: string;
  minRank?: string;
  map?: string;
  isPromoted?: string;
  search?: string;
}

export interface WalletTxQueryParams {
  page?: number;
  pageSize?: number;
  sortBy?: string;
  sortDirection?: "asc" | "desc";
  transactionType?: string;
  search?: string;
}

export function fetchLfgPosts(params: LfgQueryParams) {
  const query = new URLSearchParams();
  if (params.page) query.set("page", String(params.page));
  if (params.pageSize) query.set("pageSize", String(params.pageSize));
  if (params.sortBy) query.set("sortBy", params.sortBy);
  if (params.sortDirection) query.set("sortDirection", params.sortDirection);
  if (params.desiredRole) query.set("desiredRole", params.desiredRole);
  if (params.minRank) query.set("minRank", params.minRank);
  if (params.map) query.set("map", params.map);
  if (params.isPromoted) query.set("isPromoted", params.isPromoted);
  if (params.search) query.set("search", params.search);

  return apiRequest<PagedResult<LfgPost>>(`/api/lfg?${query.toString()}`);
}

export function createLfgPost(
  accessToken: string,
  payload: {
    squadId: string;
    title: string;
    description: string;
    desiredRole: string;
    minRank: number;
    preferredMaps: string[];
  }
) {
  return apiRequest<LfgPost>("/api/lfg", {
    method: "POST",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function updateLfgPost(
  accessToken: string,
  postId: string,
  payload: {
    title: string;
    description: string;
    desiredRole: string;
    minRank: number;
    preferredMaps: string[];
    isActive: boolean;
  }
) {
  return apiRequest<LfgPost>(`/api/lfg/${postId}`, {
    method: "PUT",
    accessToken,
    body: JSON.stringify(payload)
  });
}

export function deleteLfgPost(accessToken: string, postId: string) {
  return apiRequest<void>(`/api/lfg/${postId}`, {
    method: "DELETE",
    accessToken
  });
}

export function fetchLfgMatches(postId: string, limit = 10) {
  return apiRequest<LfgMatchmakingResponse>(`/api/lfg/${postId}/match-candidates?limit=${limit}`);
}

export function seedLfgPosts(postCount = 45) {
  return apiRequest<{ postsCreated: number }>(`/api/lfg/seed?postCount=${postCount}`, {
    method: "POST"
  });
}

export function fetchWallet(userId: string) {
  return apiRequest<Wallet>(`/api/billing/wallets/${userId}`);
}

export function claimSignupBonus(userId: string, idempotencyKey: string) {
  return apiRequest<WalletTransaction>(`/api/billing/wallets/${userId}/signup-bonus`, {
    method: "POST",
    body: JSON.stringify({ idempotencyKey })
  });
}

export function topUpWallet(
  userId: string,
  amountPln: number,
  idempotencyKey: string,
  description: string
) {
  return apiRequest<WalletTransaction>(`/api/billing/wallets/${userId}/top-up`, {
    method: "POST",
    body: JSON.stringify({ amountPln, idempotencyKey, description })
  });
}

export function fetchWalletTransactions(userId: string, params: WalletTxQueryParams) {
  const query = new URLSearchParams();
  if (params.page) query.set("page", String(params.page));
  if (params.pageSize) query.set("pageSize", String(params.pageSize));
  if (params.sortBy) query.set("sortBy", params.sortBy);
  if (params.sortDirection) query.set("sortDirection", params.sortDirection);
  if (params.transactionType) query.set("transactionType", params.transactionType);
  if (params.search) query.set("search", params.search);

  return apiRequest<PagedResult<WalletTransaction>>(
    `/api/billing/wallets/${userId}/transactions?${query.toString()}`
  );
}

export function fetchAddonCatalog() {
  return apiRequest<AddonCatalogItem[]>("/api/billing/catalog");
}

export function fetchUserAddons(userId: string) {
  return apiRequest<ActiveAddon[]>(`/api/billing/wallets/${userId}/addons`);
}

export function purchaseAddon(
  userId: string,
  payload: {
    addonType: AddonType;
    lfgPostId?: string | null;
    discountCode?: string | null;
    idempotencyKey: string;
  }
) {
  return apiRequest<PurchaseAddonResponse>(`/api/billing/wallets/${userId}/purchases`, {
    method: "POST",
    body: JSON.stringify(payload)
  });
}

export function seedBillingData(transactionCount = 120) {
  return apiRequest<{ walletsCreated: number; transactionsCreated: number }>(
    `/api/billing/seed?transactionCount=${transactionCount}`,
    { method: "POST" }
  );
}

export function runUtcExpirationWorker() {
  return apiRequest<{
    expiredAddonsCount: number;
    expiredPromotionsCount: number;
    expiredDiscountsCount: number;
    executedAtUtc: string;
  }>("/api/billing/workers/expire-utc", { method: "POST" });
}

export function getWalletPdfReportUrl(userId: string) {
  return `${API_BASE_URL}/api/billing/wallets/${userId}/report.pdf`;
}

export function getLfgPdfReportUrl(postId: string) {
  return `${API_BASE_URL}/api/lfg/${postId}/report.pdf`;
}
