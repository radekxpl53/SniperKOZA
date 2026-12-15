export interface AdminUser {
  id: string;
  email: string;
  role: string;
  isActive: boolean;
  totpEnabled: boolean;
  avatarUrl: string | null;
  steamLinked: boolean;
  steamId64: string | null;
  createdAtUtc: string;
}

export interface AdminUsersPage {
  items: AdminUser[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface IngestJobSummary {
  id: string;
  userId: string;
  steamId64: string;
  matchId: string | null;
  sourceType: string;
  status: string;
  errorMessage: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface IngestJobsPage {
  items: IngestJobSummary[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface SquadMember {
  id: string;
  squadId: string;
  userId: string;
  displayName: string;
  tacticalRole: string;
  isCaptain: boolean;
  joinedAtUtc: string;
}

export interface Squad {
  id: string;
  leaderId: string;
  name: string;
  tag: string | null;
  description: string | null;
  targetRank: string | null;
  logoUrl: string | null;
  roleBalanceIndex: number | null;
  predictedWinShare: number | null;
  memberCount: number;
  createdAtUtc: string;
  updatedAtUtc: string;
  members: SquadMember[];
}
