import { KeyRound, LogOut, QrCode, ShieldCheck, Trash2, Upload, UserCheck } from "lucide-react";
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
    if (!user || !accessToken) {
      setSteamLink(null);
      return;
    }

    setProfileEmail(user.email);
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
        <div className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <div className="mb-4 flex items-center gap-3">
            <ShieldCheck className="h-6 w-6 text-indigo-600 dark:text-indigo-400" />
            <div>
              <h1 className="text-xl font-bold">Konto i Uwierzytelnienie</h1>
              <p className="text-sm text-slate-600 dark:text-slate-400">
                Logowanie JWT + Refresh Cookie, rejestracja, reset hasła oraz 2FA TOTP.
              </p>
            </div>
          </div>

          <div className="mb-6 flex gap-2 border-b border-slate-200 pb-3 dark:border-slate-800">
            {(
              [
                ["login", "Logowanie"],
                ["register", "Rejestracja"],
                ["reset", "Reset hasła"]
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
                className={`rounded-lg px-3 py-1.5 text-sm font-medium ${
                  tab === key
                    ? "bg-indigo-600 text-white"
                    : "text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800"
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
            <AppForm onSubmit={onSubmitWrapper(loginAction.execute)} className="space-y-4">
              <div>
                <label className="mb-1 block text-sm font-medium">Adres e-mail</label>
                <input
                  type="email"
                  required
                  value={loginEmail}
                  onChange={(e) => setLoginEmail(e.target.value)}
                  placeholder="gracz@sniperkoza.local"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <div>
                <label className="mb-1 block text-sm font-medium">Hasło</label>
                <input
                  type="password"
                  required
                  value={loginPassword}
                  onChange={(e) => setLoginPassword(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <ActionButton type="submit" isPending={loginAction.isPending} pendingLabel="Logowanie...">
                Zaloguj się
              </ActionButton>
            </AppForm>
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
          {user.avatarUrl ? (
            <img
              src={`${API_BASE_URL}${user.avatarUrl}`}
              alt="Avatar użytkownika"
              className="max-h-20 w-auto rounded-lg border border-slate-200 object-contain dark:border-slate-700"
            />
          ) : (
            <div className="flex h-16 w-16 items-center justify-center rounded-lg bg-indigo-100 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
              <UserCheck className="h-7 w-7" />
            </div>
          )}
          <div>
            <h1 className="text-xl font-bold">{user.email}</h1>
            <p className="text-sm text-slate-600 dark:text-slate-400">
              Rola: <span className="font-semibold">{user.role}</span> · 2FA TOTP:{" "}
              <span className="font-semibold">{user.totpEnabled ? "Aktywne" : "Wyłączone"}</span>
            </p>
          </div>
        </div>
        <ActionButton type="button" variant="secondary" onClick={() => void logout()}>
          <LogOut className="h-4 w-4" /> Wyloguj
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
          <div className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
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

          <div className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
            <div className="mb-3 flex items-center gap-2">
              <KeyRound className="h-5 w-5 text-indigo-600 dark:text-indigo-400" />
              <h2 className="text-lg font-semibold">Powiązanie konta Steam</h2>
            </div>

            {steamLink?.linked && (
              <p className="mb-3 text-xs text-slate-600 dark:text-slate-400">
                Połączono: <strong>{steamLink.steamId64}</strong> · AuthCode: <code>{steamLink.maskedAuthCode}</code>
              </p>
            )}

            <AppForm onSubmit={onSubmitWrapper(steamSaveAction.execute)} className="space-y-3">
              <div>
                <label className="mb-1 block text-sm font-medium">SteamID64 (17 cyfr)</label>
                <input
                  type="text"
                  value={steamId64}
                  onChange={(e) => setSteamId64(e.target.value)}
                  placeholder="76561198000000001"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <div>
                <label className="mb-1 block text-sm font-medium">Game Authentication Code (szyfrowany AES)</label>
                <input
                  type="password"
                  value={authCode}
                  onChange={(e) => setAuthCode(e.target.value)}
                  placeholder="XXXX-XXXXX-XXXX"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <div>
                <label className="mb-1 block text-sm font-medium">Known Sharecode (opcjonalnie)</label>
                <input
                  type="text"
                  value={knownSharecode}
                  onChange={(e) => setKnownSharecode(e.target.value)}
                  placeholder="CSGO-xxxxx-xxxxx-xxxxx-xxxxx-xxxxx"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <div className="flex gap-2">
                <ActionButton type="submit" isPending={steamSaveAction.isPending}>
                  Zapisz SteamLink
                </ActionButton>
                {steamLink?.linked && (
                  <ActionButton
                    type="button"
                    variant="danger"
                    isPending={steamDeleteAction.isPending}
                    onClick={() => void steamDeleteAction.execute()}
                  >
                    Odłącz Steam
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
