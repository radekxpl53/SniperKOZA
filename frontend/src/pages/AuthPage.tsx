import { ExternalLink, Info, KeyRound, LogOut, QrCode, ShieldCheck, Trash2, Upload, UserCheck } from "lucide-react";
import { useEffect, useState, type ChangeEvent, type FormEvent } from "react";
import { ActionButton } from "../components/ui/ActionButton";
import { AppForm } from "../components/ui/AppForm";
import { LoadingOverlay } from "../components/ui/LoadingOverlay";
import { useAuth } from "../context/AuthContext";
import { useAsyncAction } from "../hooks/useAsyncAction";
import {
  API_BASE_URL,
  confirmPasswordReset,
  confirmTotp,
  deleteAvatar,
  deleteSteamLink,
  disableTotp,
  fetchSteamLink,
  loginAccount,
  registerAccount,
  requestPasswordReset,
  setupTotp,
  updateProfile,
  uploadAvatar,
  upsertSteamLink,
  verifyLoginTotp
} from "../services/identityApi";
import type { SteamLinkStatus, TotpSetupResponse } from "../types/auth";

type GuestTab = "login" | "register" | "reset";

export function AuthPage() {
  const { accessToken, user, isInitializing, setSession, setUser, reloadProfile, logout } = useAuth();

  const [tab, setTab] = useState<GuestTab>("login");
  const [notice, setNotice] = useState<string | null>(null);

  // stan logowania + wyzwania 2FA TOTP
  const [loginEmail, setLoginEmail] = useState("");
  const [loginPassword, setLoginPassword] = useState("");
  const [mfaChallengeToken, setMfaChallengeToken] = useState<string | null>(null);
  const [mfaCode, setMfaCode] = useState("");

  // stan rejestracji
  const [regEmail, setRegEmail] = useState("");
  const [regPassword, setRegPassword] = useState("");
  const [regRole, setRegRole] = useState("Player");

  // stan resetu hasła
  const [resetEmail, setResetEmail] = useState("");
  const [devResetToken, setDevResetToken] = useState<string | null>(null);
  const [resetTokenInput, setResetTokenInput] = useState("");
  const [resetNewPassword, setResetNewPassword] = useState("");

  // stan profilu i 4-krokowego TOTP
  const [profileEmail, setProfileEmail] = useState("");
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [totpSetup, setTotpSetup] = useState<TotpSetupResponse | null>(null);
  const [totpCode, setTotpCode] = useState("");
  const [disableTotpCode, setDisableTotpCode] = useState("");
  const [avatarFile, setAvatarFile] = useState<File | null>(null);

  // stan SteamLink
  const [steamLink, setSteamLink] = useState<SteamLinkStatus | null>(null);
  const [steamId64, setSteamId64] = useState("");
  const [authCode, setAuthCode] = useState("");
  const [knownSharecode, setKnownSharecode] = useState("");

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const steamStatus = params.get("steam");
    if (steamStatus === "error") {
      const reason = params.get("reason") ?? "unknown";
      const map: Record<string, string> = {
        invalid_state: "Sesja logowania Steam wygasła (błędny parametr state). Spróbuj ponownie.",
        invalid_signature: "Steam nie potwierdził podpisu logowania OpenID.",
        account_disabled: "To konto zostało zablokowane przez administratora.",
        login_failed: "Nie udało się zalogować przez Steam."
      };
      setNotice(map[reason] ?? "Logowanie przez Steam nie powiodło się.");
    } else if (steamStatus === "ok") {
      setNotice("Zalogowano pomyślnie przez Steam.");
    }
  }, []);

  useEffect(() => {
    if (!user || !accessToken) {
      setSteamLink(null);
      return;
    }

    setProfileEmail(user.email.endsWith("@steam.local") ? "" : user.email);
    fetchSteamLink(accessToken)
      .then((status) => {
        setSteamLink(status);
        setSteamId64(status.steamId64 ?? "");
        setKnownSharecode(status.knownSharecode ?? "");
      })
      .catch(() => {
        // brak powiązania nie blokuje widoku profilu
      });
  }, [user, accessToken]);

  const loginAction = useAsyncAction(async () => {
    setNotice(null);
    const res = await loginAccount({ email: loginEmail, password: loginPassword });
    if (res.requiresTotp && res.challengeToken) {
      setMfaChallengeToken(res.challengeToken);
      setNotice("Hasło poprawne — podaj 6-cyfrowy kod z Google Authenticator.");
      return;
    }
    if (res.accessToken && res.user) {
      setSession(res.accessToken, res.user);
    }
  });

  const mfaAction = useAsyncAction(async () => {
    if (!mfaChallengeToken) {
      return;
    }
    setNotice(null);
    const res = await verifyLoginTotp({ challengeToken: mfaChallengeToken, code: mfaCode });
    if (res.accessToken && res.user) {
      setMfaChallengeToken(null);
      setMfaCode("");
      setSession(res.accessToken, res.user);
    }
  });

  const registerAction = useAsyncAction(async () => {
    setNotice(null);
    const res = await registerAccount({ email: regEmail, password: regPassword, role: regRole });
    if (res.accessToken && res.user) {
      setSession(res.accessToken, res.user);
    }
  });

  const resetReqAction = useAsyncAction(async () => {
    setNotice(null);
    const res = await requestPasswordReset(resetEmail);
    setNotice(res.message);
    setDevResetToken(res.devResetToken);
    if (res.devResetToken) {
      setResetTokenInput(res.devResetToken);
    }
  });

  const resetConfirmAction = useAsyncAction(async () => {
    setNotice(null);
    const res = await confirmPasswordReset({ token: resetTokenInput, newPassword: resetNewPassword });
    setNotice(res.message);
    setResetTokenInput("");
    setResetNewPassword("");
    setDevResetToken(null);
    setTab("login");
  });

  const profileAction = useAsyncAction(async () => {
    if (!accessToken) {
      return;
    }
    setNotice(null);
    const updated = await updateProfile(accessToken, {
      email: profileEmail,
      currentPassword: currentPassword || undefined,
      newPassword: newPassword || undefined
    });
    setUser(updated);
    setCurrentPassword("");
    setNewPassword("");
    setNotice("Dane profilu zostały zaktualizowane.");
  });

  const totpSetupAction = useAsyncAction(async () => {
    if (!accessToken) {
      return;
    }
    setNotice(null);
    const data = await setupTotp(accessToken);
    setTotpSetup(data);
    setNotice("Krok 1–2: Zeskanuj kod QR w Google Authenticator i wpisz kod weryfikacyjny poniżej.");
  });

  const totpConfirmAction = useAsyncAction(async () => {
    if (!accessToken) {
      return;
    }
    setNotice(null);
    const updated = await confirmTotp(accessToken, totpCode);
    setUser(updated);
    setTotpSetup(null);
    setTotpCode("");
    setNotice("2FA TOTP zostało aktywowane.");
  });

  const totpDisableAction = useAsyncAction(async () => {
    if (!accessToken) {
      return;
    }
    setNotice(null);
    const updated = await disableTotp(accessToken, disableTotpCode);
    setUser(updated);
    setDisableTotpCode("");
    setNotice("2FA TOTP zostało wyłączone.");
  });

  const avatarUploadAction = useAsyncAction(async () => {
    if (!accessToken || !avatarFile) {
      return;
    }
    setNotice(null);
    await uploadAvatar(accessToken, avatarFile);
    await reloadProfile();
    setAvatarFile(null);
    setNotice("Avatar został zapisany na backendzie.");
  });

  const avatarDeleteAction = useAsyncAction(async () => {
    if (!accessToken) {
      return;
    }
    setNotice(null);
    await deleteAvatar(accessToken);
    await reloadProfile();
    setNotice("Avatar został usunięty.");
  });

  const steamSaveAction = useAsyncAction(async () => {
    if (!accessToken) {
      return;
    }
    setNotice(null);
    const status = await upsertSteamLink(accessToken, {
      steamId64,
      authCode,
      knownSharecode: knownSharecode || undefined
    });
    setSteamLink(status);
    setAuthCode("");
    await reloadProfile();
    setNotice("Powiązanie Steam zapisane (AuthCode zaszyfrowany AES).");
  });

  const steamDeleteAction = useAsyncAction(async () => {
    if (!accessToken) {
      return;
    }
    setNotice(null);
    await deleteSteamLink(accessToken);
    setSteamLink({ linked: false, steamId64: null, hasAuthCode: false, maskedAuthCode: null, knownSharecode: null });
    setSteamId64("");
    setKnownSharecode("");
    await reloadProfile();
    setNotice("Powiązanie Steam usunięte.");
  });

  if (isInitializing) {
    return <LoadingOverlay visible={true} message="Sprawdzanie aktywnej sesji..." />;
  }

  const activeError =
    loginAction.errorMessage ||
    mfaAction.errorMessage ||
    registerAction.errorMessage ||
    resetReqAction.errorMessage ||
    resetConfirmAction.errorMessage ||
    profileAction.errorMessage ||
    totpSetupAction.errorMessage ||
    totpConfirmAction.errorMessage ||
    totpDisableAction.errorMessage ||
    avatarUploadAction.errorMessage ||
    avatarDeleteAction.errorMessage ||
    steamSaveAction.errorMessage ||
    steamDeleteAction.errorMessage;

  const onSubmitWrapper = (handler: () => Promise<unknown>) => (event: FormEvent) => {
    event.preventDefault();
    void handler();
  };

  if (!user) {
    return (
      <div className="mx-auto max-w-xl space-y-6">
        <div className="rounded-lg border border-slate-200 bg-white p-6 dark:border-[#1e2631] dark:bg-[#11161d]">
          <div className="mb-4 flex items-center gap-3">
            <ShieldCheck className="h-6 w-6 text-indigo-600 dark:text-indigo-400" />
            <div>
              <h1 className="text-xl font-bold">Account &amp; Sign In</h1>
              <p className="text-sm text-slate-600 dark:text-[#8b949e]">
                Sign in with Steam or email/password (optional 2FA TOTP).
              </p>
            </div>
          </div>

          <div className="mb-6 flex gap-2 border-b border-slate-200 pb-3 dark:border-[#1e2631]">
            {(
              [
                ["login", "Sign In"],
                ["register", "Register"],
                ["reset", "Reset Password"]
              ] as const
            ).map(([key, label]) => (
              <button
                key={key}
                type="button"
                onClick={() => {
                  setTab(key);
                  setMfaChallengeToken(null);
                  setNotice(null);
                }}
                className={`rounded-md px-3 py-1.5 text-xs font-semibold transition ${
                  tab === key
                    ? "bg-[#e0a243] text-[#0b0e13]"
                    : "text-slate-600 hover:bg-slate-100 dark:text-[#8b949e] dark:hover:bg-[#1f2630]"
                }`}
              >
                {label}
              </button>
            ))}
          </div>

          {notice && (
            <div className="mb-4 rounded-lg border border-emerald-300 bg-emerald-50 px-3 py-2 text-sm text-emerald-800 dark:border-emerald-800 dark:bg-emerald-950/50 dark:text-emerald-300">
              {notice}
            </div>
          )}

          {activeError && (
            <div className="mb-4 rounded-lg border border-rose-300 bg-rose-50 px-3 py-2 text-sm text-rose-800 dark:border-rose-800 dark:bg-rose-950/50 dark:text-rose-300">
              {activeError}
            </div>
          )}

          {tab === "login" && !mfaChallengeToken && (
            <div className="space-y-4">
              <a
                href={`${API_BASE_URL}/api/identity/steam/login?returnUrl=${encodeURIComponent("/matches")}`}
                className="flex w-full items-center justify-center gap-2.5 rounded-md border border-[#2a3340] bg-[#171a21] px-4 py-2.5 text-sm font-semibold text-white transition hover:bg-[#1f2630]"
              >
                <span className="inline-flex h-5 w-5 items-center justify-center rounded-full bg-[#66c0f4] text-[10px] font-black text-[#171a21]">
                  S
                </span>
                <span>Sign in with Steam</span>
              </a>

              <div className="flex items-center gap-3 text-[11px] uppercase tracking-wider text-slate-400">
                <span className="h-px flex-1 bg-slate-200 dark:bg-[#1e2631]" />
                <span>or email</span>
                <span className="h-px flex-1 bg-slate-200 dark:bg-[#1e2631]" />
              </div>

              <AppForm onSubmit={onSubmitWrapper(loginAction.execute)} className="space-y-4">
                <div>
                  <label className="mb-1 block text-sm font-medium">Email</label>
                  <input
                    type="email"
                    required
                    value={loginEmail}
                    onChange={(e) => setLoginEmail(e.target.value)}
                    placeholder="player@sniperkoza.gg"
                    className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm dark:border-[#2a3340] dark:bg-[#0d1117]"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-sm font-medium">Password</label>
                  <input
                    type="password"
                    required
                    value={loginPassword}
                    onChange={(e) => setLoginPassword(e.target.value)}
                    className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm dark:border-[#2a3340] dark:bg-[#0d1117]"
                  />
                </div>
                <ActionButton type="submit" variant="amber" isPending={loginAction.isPending} pendingLabel="Signing in..." className="w-full rounded-md">
                  Sign in
                </ActionButton>
              </AppForm>
            </div>
          )}

          {tab === "login" && mfaChallengeToken && (
            <AppForm onSubmit={onSubmitWrapper(mfaAction.execute)} className="space-y-4">
              <p className="text-sm text-slate-600 dark:text-slate-300">
                Krok 2 (TOTP): przepisz 6-cyfrowy kod z aplikacji uwierzytelniającej.
              </p>
              <div>
                <label className="mb-1 block text-sm font-medium">Kod TOTP (6 cyfr)</label>
                <input
                  type="text"
                  inputMode="numeric"
                  value={mfaCode}
                  onChange={(e) => setMfaCode(e.target.value)}
                  placeholder="123456"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm tracking-widest dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <div className="flex gap-2">
                <ActionButton type="submit" isPending={mfaAction.isPending} pendingLabel="Weryfikacja...">
                  Potwierdź kod TOTP
                </ActionButton>
                <ActionButton
                  type="button"
                  variant="secondary"
                  onClick={() => {
                    setMfaChallengeToken(null);
                    setMfaCode("");
                  }}
                >
                  Wróć
                </ActionButton>
              </div>
            </AppForm>
          )}

          {tab === "register" && (
            <AppForm onSubmit={onSubmitWrapper(registerAction.execute)} className="space-y-4">
              <div>
                <label className="mb-1 block text-sm font-medium">Adres e-mail</label>
                <input
                  type="email"
                  required
                  value={regEmail}
                  onChange={(e) => setRegEmail(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <div>
                <label className="mb-1 block text-sm font-medium">Hasło (min. 8 znaków, litera + cyfra)</label>
                <input
                  type="password"
                  required
                  value={regPassword}
                  onChange={(e) => setRegPassword(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <div>
                <label className="mb-1 block text-sm font-medium">Rola w systemie</label>
                <select
                  value={regRole}
                  onChange={(e) => setRegRole(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                >
                  <option value="Player">Gracz (Player)</option>
                  <option value="Leader">Lider squadu (Leader)</option>
                </select>
              </div>
              <ActionButton type="submit" isPending={registerAction.isPending} pendingLabel="Tworzenie konta...">
                Utwórz konto
              </ActionButton>
            </AppForm>
          )}

          {tab === "reset" && (
            <div className="space-y-6">
              <AppForm onSubmit={onSubmitWrapper(resetReqAction.execute)} className="space-y-3">
                <div>
                  <label className="mb-1 block text-sm font-medium">1. Wygeneruj jednorazowy token resetu</label>
                  <input
                    type="email"
                    required
                    value={resetEmail}
                    onChange={(e) => setResetEmail(e.target.value)}
                    placeholder="adres@domena.pl"
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                  />
                </div>
                <ActionButton type="submit" variant="secondary" isPending={resetReqAction.isPending}>
                  Poproś o reset hasła
                </ActionButton>
              </AppForm>

              {devResetToken && (
                <div className="rounded-lg border border-amber-300 bg-amber-50 p-3 text-xs text-amber-900 dark:border-amber-800 dark:bg-amber-950/50 dark:text-amber-200">
                  Tryb Development — token jednorazowy: <code className="font-mono font-bold">{devResetToken}</code>
                </div>
              )}

              <AppForm onSubmit={onSubmitWrapper(resetConfirmAction.execute)} className="space-y-3 border-t border-slate-200 pt-4 dark:border-slate-800">
                <div>
                  <label className="mb-1 block text-sm font-medium">2. Token resetu</label>
                  <input
                    type="text"
                    required
                    value={resetTokenInput}
                    onChange={(e) => setResetTokenInput(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-sm font-medium">Nowe hasło</label>
                  <input
                    type="password"
                    required
                    value={resetNewPassword}
                    onChange={(e) => setResetNewPassword(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                  />
                </div>
                <ActionButton type="submit" isPending={resetConfirmAction.isPending}>
                  Ustaw nowe hasło
                </ActionButton>
              </AppForm>
            </div>
          )}
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="flex items-center gap-4">
          {user.avatarUrl || user.steamAvatarUrl ? (
            <img
              src={user.avatarUrl ? `${API_BASE_URL}${user.avatarUrl}` : user.steamAvatarUrl!}
              alt="Avatar użytkownika"
              className="h-16 w-16 rounded-md border border-slate-200 object-cover dark:border-[#2a3340]"
            />
          ) : (
            <div className="flex h-16 w-16 items-center justify-center rounded-md bg-indigo-100 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
              <UserCheck className="h-7 w-7" />
            </div>
          )}
          <div>
            <h1 className="text-xl font-bold">
              {user.personaName ?? (user.email.endsWith("@steam.local") ? "Steam Account" : user.email)}
            </h1>
            <p className="text-sm text-slate-600 dark:text-[#8b949e]">
              Role: <span className="font-semibold">{user.role}</span> · 2FA TOTP:{" "}
              <span className="font-semibold">{user.totpEnabled ? "Enabled" : "Off"}</span>
            </p>
          </div>
        </div>
        <ActionButton type="button" variant="secondary" onClick={() => void logout()}>
          <LogOut className="h-4 w-4" /> Log out
        </ActionButton>
      </div>

      {notice && (
        <div className="rounded-lg border border-emerald-300 bg-emerald-50 px-4 py-2 text-sm text-emerald-800 dark:border-emerald-800 dark:bg-emerald-950/50 dark:text-emerald-300">
          {notice}
        </div>
      )}

      {activeError && (
        <div className="rounded-lg border border-rose-300 bg-rose-50 px-4 py-2 text-sm text-rose-800 dark:border-rose-800 dark:bg-rose-950/50 dark:text-rose-300">
          {activeError}
        </div>
      )}

      <div className="grid gap-6 lg:grid-cols-2">
        <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <h2 className="mb-4 text-lg font-semibold">Profil i dynamiczny avatar</h2>

          <AppForm onSubmit={onSubmitWrapper(avatarUploadAction.execute)} className="mb-6 space-y-3 border-b border-slate-200 pb-5 dark:border-slate-800">
            <label className="block text-sm font-medium">Wgraj avatar (PNG / JPG / WebP, zachowanie proporcji)</label>
            <input
              type="file"
              accept=".png,.jpg,.jpeg,.webp"
              onChange={(e: ChangeEvent<HTMLInputElement>) => setAvatarFile(e.target.files?.[0] ?? null)}
              className="block w-full text-sm text-slate-600 dark:text-slate-300"
            />
            <div className="flex gap-2">
              <ActionButton type="submit" disabled={!avatarFile} isPending={avatarUploadAction.isPending}>
                <Upload className="h-4 w-4" /> Zapisz avatar
              </ActionButton>
              {user.avatarUrl && (
                <ActionButton
                  type="button"
                  variant="danger"
                  isPending={avatarDeleteAction.isPending}
                  onClick={() => void avatarDeleteAction.execute()}
                >
                  <Trash2 className="h-4 w-4" /> Usuń
                </ActionButton>
              )}
            </div>
          </AppForm>

          <AppForm onSubmit={onSubmitWrapper(profileAction.execute)} className="space-y-3">
            <div>
              <label className="mb-1 block text-sm font-medium">Adres e-mail</label>
              <input
                type="email"
                value={profileEmail}
                onChange={(e) => setProfileEmail(e.target.value)}
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="mb-1 block text-sm font-medium">Obecne hasło (do zmiany hasła)</label>
              <input
                type="password"
                value={currentPassword}
                onChange={(e) => setCurrentPassword(e.target.value)}
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="mb-1 block text-sm font-medium">Nowe hasło (opcjonalnie)</label>
              <input
                type="password"
                value={newPassword}
                onChange={(e) => setNewPassword(e.target.value)}
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
            </div>
            <ActionButton type="submit" isPending={profileAction.isPending}>
              Zapisz profil
            </ActionButton>
          </AppForm>
        </section>

        <section className="space-y-6">
          <div className="rounded-lg border border-slate-200 bg-white p-6 dark:border-[#1e2631] dark:bg-[#11161d]">
            <div className="mb-3 flex items-center gap-2">
              <QrCode className="h-5 w-5 text-indigo-600 dark:text-indigo-400" />
              <h2 className="text-lg font-semibold">4-krokowe 2FA TOTP</h2>
            </div>

            {!user.totpEnabled ? (
              <div className="space-y-4">
                <ActionButton type="button" variant="secondary" isPending={totpSetupAction.isPending} onClick={() => void totpSetupAction.execute()}>
                  1. Wygeneruj sekret i kod QR
                </ActionButton>

                {totpSetup && (
                  <div className="space-y-3 rounded-xl border border-slate-200 p-4 dark:border-slate-800">
                    <img
                      src={totpSetup.qrCodeUrl}
                      alt="Kod QR TOTP"
                      className="h-44 w-44 rounded-lg border border-slate-200 bg-white p-2 object-contain"
                    />
                    <p className="text-xs text-slate-600 dark:text-slate-400">
                      Sekret ręczny: <code className="font-mono font-bold">{totpSetup.secret}</code>
                    </p>
                    <AppForm onSubmit={onSubmitWrapper(totpConfirmAction.execute)} className="space-y-2">
                      <label className="block text-sm font-medium">3. Wpisz 6-cyfrowy kod z Google Authenticator</label>
                      <input
                        type="text"
                        inputMode="numeric"
                        value={totpCode}
                        onChange={(e) => setTotpCode(e.target.value)}
                        placeholder="123456"
                        className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm tracking-widest dark:border-slate-700 dark:bg-slate-950"
                      />
                      <ActionButton type="submit" isPending={totpConfirmAction.isPending}>
                        Potwierdź i aktywuj TOTP
                      </ActionButton>
                    </AppForm>
                  </div>
                )}
              </div>
            ) : (
              <AppForm onSubmit={onSubmitWrapper(totpDisableAction.execute)} className="space-y-3">
                <p className="text-sm text-emerald-700 dark:text-emerald-300">
                  TOTP aktywne — każde logowanie wymaga podania 6-cyfrowego kodu w drugim kroku.
                </p>
                <input
                  type="text"
                  inputMode="numeric"
                  value={disableTotpCode}
                  onChange={(e) => setDisableTotpCode(e.target.value)}
                  placeholder="Aktualny kod TOTP do wyłączenia"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
                <ActionButton type="submit" variant="danger" isPending={totpDisableAction.isPending}>
                  Wyłącz TOTP
                </ActionButton>
              </AppForm>
            )}
          </div>

          <div className="rounded-lg border border-slate-200 bg-white p-6 dark:border-[#1e2631] dark:bg-[#11161d]">
            <div className="mb-3 flex items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <KeyRound className="h-5 w-5 text-amber-600 dark:text-[#e0a243]" />
                <h2 className="text-lg font-semibold">Steam Account Link</h2>
              </div>
              {steamLink?.linked && (
                <span className="rounded-full border border-emerald-500/30 bg-emerald-500/10 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700 dark:text-[#3fb950]">
                  Linked
                </span>
              )}
            </div>

            {steamLink?.linked && (
              <p className="mb-3 text-xs text-slate-600 dark:text-[#8b949e]">
                SteamID64: <strong className="font-mono text-slate-900 dark:text-white">{steamLink.steamId64}</strong> · AuthCode:{" "}
                <span className="font-mono text-slate-700 dark:text-[#c9d1d9]">
                  {steamLink.maskedAuthCode?.trim() ? steamLink.maskedAuthCode : "not set"}
                </span>
              </p>
            )}

            <div className="mb-4 rounded-md border border-slate-200 bg-slate-50 p-3 text-xs text-slate-600 dark:border-[#1e2631] dark:bg-[#0d1117] dark:text-[#8b949e]">
              <div className="mb-1.5 flex items-center gap-1.5 font-semibold text-slate-800 dark:text-[#e6edf3]">
                <Info className="h-3.5 w-3.5 text-amber-600 dark:text-[#e0a243]" />
                <span>How to get your CS2 sync codes</span>
              </div>
              <ol className="list-decimal space-y-1 pl-4 text-[11px] leading-relaxed">
                <li>
                  Open Valve&apos;s official{" "}
                  <a
                    href="https://help.steampowered.com/en/wizard/HelpWithGameIssue/?appid=730&issueid=128"
                    target="_blank"
                    rel="noreferrer noopener"
                    className="inline-flex items-center gap-1 font-semibold text-amber-700 underline underline-offset-2 hover:text-amber-600 dark:text-[#e0a243] dark:hover:text-[#f0b95e]"
                  >
                    Steam Support CS2 Match History page
                    <ExternalLink className="h-3 w-3" />
                  </a>{" "}
                  (sign in only on official steampowered.com).
                </li>
                <li>
                  Generate your <strong>Game Authentication Code</strong> (format <code>XXXX-XXXXX-XXXX</code>) and copy it below. It is encrypted with AES-256 before saving.
                </li>
                <li>
                  For <strong>Known Sharecode</strong>, copy your latest match token from the same page — or inside CS2 via <strong>Watch → Your Matches → Copy Share Code</strong>.
                </li>
              </ol>
            </div>

            <AppForm onSubmit={onSubmitWrapper(steamSaveAction.execute)} className="space-y-3">
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700 dark:text-[#c9d1d9]">
                  SteamID64 (17 digits)
                </label>
                <input
                  type="text"
                  value={steamId64}
                  onChange={(e) => setSteamId64(e.target.value)}
                  placeholder="76561198000000001"
                  className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 font-mono text-sm dark:border-[#2a3340] dark:bg-[#0d1117]"
                />
                <p className="mt-1 text-[11px] text-slate-500 dark:text-[#6e7681]">
                  Auto-filled when you sign in with Steam. Otherwise find it in Steam → Account details.
                </p>
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700 dark:text-[#c9d1d9]">
                  Game Authentication Code (AES encrypted)
                </label>
                <input
                  type="password"
                  value={authCode}
                  onChange={(e) => setAuthCode(e.target.value)}
                  placeholder="XXXX-XXXXX-XXXX"
                  className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 font-mono text-sm dark:border-[#2a3340] dark:bg-[#0d1117]"
                />
                <p className="mt-1 text-[11px] text-slate-500 dark:text-[#6e7681]">
                  Required only for automatic Premier demo syncing. Stored encrypted and never shown in plain text.
                </p>
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700 dark:text-[#c9d1d9]">
                  Known Sharecode (optional)
                </label>
                <input
                  type="text"
                  value={knownSharecode}
                  onChange={(e) => setKnownSharecode(e.target.value)}
                  placeholder="CSGO-xxxxx-xxxxx-xxxxx-xxxxx-xxxxx"
                  className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 font-mono text-sm dark:border-[#2a3340] dark:bg-[#0d1117]"
                />
                <p className="mt-1 text-[11px] text-slate-500 dark:text-[#6e7681]">
                  Starting point for fetching newer matches automatically (newest CS2 match share code).
                </p>
              </div>
              <div className="flex gap-2 pt-1">
                <ActionButton type="submit" variant="amber" isPending={steamSaveAction.isPending} className="rounded-md">
                  Save Steam Link
                </ActionButton>
                {steamLink?.linked && (
                  <ActionButton
                    type="button"
                    variant="danger"
                    isPending={steamDeleteAction.isPending}
                    onClick={() => void steamDeleteAction.execute()}
                    className="rounded-md"
                  >
                    Unlink Steam
                  </ActionButton>
                )}
              </div>
            </AppForm>
          </div>
        </section>
      </div>
    </div>
  );
}
