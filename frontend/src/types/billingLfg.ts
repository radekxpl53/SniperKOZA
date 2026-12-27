export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface LfgPost {
  id: string;
  squadId: string;
  authorUserId: string;
  squadName: string;
  title: string;
  description: string;
  desiredRole: string;
  minRank: number;
  preferredMaps: string[];
  isActive: boolean;
  isPromoted: boolean;
  promotedUntilUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface LfgCandidateMatch {
  userId: string;
  steamId64: string;
  dominantTacticalRole: string;
  matchScore: number;
  roleMembershipScore: number;
  gapCoverageBonus: number;
  ema5Adr: number;
  ema5Kast: number;
  explanation: string;
}

export interface LfgMatchmakingResponse {
  lfgPostId: string;
  squadId: string;
  desiredRole: string;
  missingSquadRoles: string[];
  candidates: LfgCandidateMatch[];
}

export interface Wallet {
  id: string;
  userId: string;
  balancePln: number;
  signupBonusClaimed: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface WalletTransaction {
  id: string;
  walletId: string;
  amountPln: number;
  balanceAfterPln: number;
  transactionType: string;
  description: string;
  idempotencyKey: string;
  createdAtUtc: string;
}

export type AddonType =
  | "LfgPromotion24h"
  | "LfgPromotion72h"
  | "LfgPromotion7d"
  | "ProfileCosmeticPack"
  | "ExtendedPdfReports";

export interface AddonCatalogItem {
  addonType: AddonType;
  name: string;
  description: string;
  durationHours: number;
  basePricePln: number;
  effectivePricePln: number;
  activeDiscountCode: string | null;
  discountPercent: number | null;
}

export interface ActiveAddon {
  id: string;
  userId: string;
  lfgPostId: string | null;
  addonType: string;
  isActive: boolean;
  expiresAtUtc: string;
  createdAtUtc: string;
}

export interface PurchaseAddonResponse {
  addon: ActiveAddon;
  transaction: WalletTransaction;
  basePricePln: number;
  finalPricePln: number;
  discountAppliedPercent: number;
  discountCode: string | null;
}
