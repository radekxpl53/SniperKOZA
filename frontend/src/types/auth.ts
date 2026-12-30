export interface UserProfile {
  id: string;
  email: string;
  role: string;
  totpEnabled: boolean;
  avatarUrl: string | null;
  isActive: boolean;
  createdAtUtc: string;
  steamLinked: boolean;
  steamId64: string | null;
  personaName?: string | null;
  steamAvatarUrl?: string | null;
}

export interface AuthResponse {
  requiresTotp: boolean;
  challengeToken: string | null;
  accessToken: string | null;
  expiresInSeconds: number | null;
  user: UserProfile | null;
}

export interface TotpSetupResponse {
  secret: string;
  otpAuthUri: string;
  qrCodeUrl: string;
}

export interface PasswordResetResponse {
  message: string;
  devResetToken: string | null;
}

export interface SteamLinkStatus {
  linked: boolean;
  steamId64: string | null;
  hasAuthCode: boolean;
  maskedAuthCode: string | null;
  knownSharecode: string | null;
}
