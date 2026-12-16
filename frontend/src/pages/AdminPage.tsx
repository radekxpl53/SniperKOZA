import { Activity, ShieldAlert, ShieldCheck, Trash2, UserPlus } from "lucide-react";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import { ActionButton } from "../components/ui/ActionButton";
import { AppForm } from "../components/ui/AppForm";
import { useAuth } from "../context/AuthContext";
import { useAsyncAction } from "../hooks/useAsyncAction";
import {
  createAdminUser,
  deleteAdminUser,
  fetchAdminUsers,
  fetchIngestJobs,
  moderateUserAvatar,
  updateAdminUser
} from "../services/adminApi";
import type { AdminUsersPage, IngestJobsPage } from "../types/adminSquads";

export function AdminPage() {
  const { accessToken, user } = useAuth();
  const [tab, setTab] = useState<"users" | "ingest">("users");
  const [notice, setNotice] = useState<string | null>(null);

  // SFWP użytkowników (po stronie backendu)
  const [search, setSearch] = useState("");
  const [roleFilter, setRoleFilter] = useState("");
  const [activeFilter, setActiveFilter] = useState("");
  const [sortBy, setSortBy] = useState("createdAt");
  const [sortDir, setSortDir] = useState("desc");
  const [page, setPage] = useState(1);
  const [usersPage, setUsersPage] = useState<AdminUsersPage | null>(null);

  // tworzenie nowego użytkownika przez admina
  const [newEmail, setNewEmail] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [newRole, setNewRole] = useState("Player");

  // monitoring ingestu
  const [jobStatus, setJobStatus] = useState("");
  const [jobSearch, setJobSearch] = useState("");
  const [jobPage, setJobPage] = useState(1);
  const [jobsPage, setJobsPage] = useState<IngestJobsPage | null>(null);

  const loadUsers = useCallback(async () => {
    if (!accessToken || user?.role !== "Admin") return;
    const data = await fetchAdminUsers(accessToken, {
      search,
      role: roleFilter,
      isActive: activeFilter,
      sortBy,
      sortDirection: sortDir,
      page,
      pageSize: 10
    });
    setUsersPage(data);
  }, [accessToken, user?.role, search, roleFilter, activeFilter, sortBy, sortDir, page]);

  const loadJobs = useCallback(async () => {
    if (!accessToken || user?.role !== "Admin") return;
    const data = await fetchIngestJobs(accessToken, {
      status: jobStatus,
      search: jobSearch,
      page: jobPage,
      pageSize: 10
    });
    setJobsPage(data);
  }, [accessToken, user?.role, jobStatus, jobSearch, jobPage]);

  useEffect(() => {
    if (tab === "users") {
      void loadUsers();
    } else {
      void loadJobs();
    }
  }, [tab, loadUsers, loadJobs]);

  const createAction = useAsyncAction(async () => {
    if (!accessToken) return;
    setNotice(null);
    await createAdminUser(accessToken, {
      email: newEmail,
      password: newPassword,
      role: newRole,
      isActive: true
    });
    setNewEmail("");
    setNewPassword("");
    setNotice("Użytkownik został utworzony.");
    await loadUsers();
  });

  const toggleActiveAction = useAsyncAction(async (targetId: string, nextActive: boolean) => {
    if (!accessToken) return;
    setNotice(null);
    await updateAdminUser(accessToken, targetId, { isActive: nextActive });
    setNotice(nextActive ? "Konto aktywowane." : "Konto zablokowane.");
    await loadUsers();
  });

  const changeRoleAction = useAsyncAction(async (targetId: string, role: string) => {
    if (!accessToken) return;
    setNotice(null);
    await updateAdminUser(accessToken, targetId, { role });
    setNotice(`Zmieniono rolę na ${role}.`);
    await loadUsers();
  });

  const deleteAction = useAsyncAction(async (targetId: string) => {
    if (!accessToken) return;
    setNotice(null);
    await deleteAdminUser(accessToken, targetId);
    setNotice("Użytkownik został usunięty.");
    await loadUsers();
  });

  const moderateAvatarAction = useAsyncAction(async (targetId: string) => {
    if (!accessToken) return;
    setNotice(null);
    await moderateUserAvatar(accessToken, targetId);
    setNotice("Avatar użytkownika został usunięty przez moderację.");
    await loadUsers();
  });

  if (!user || user.role !== "Admin") {
    return (
      <div className="mx-auto max-w-xl rounded-2xl border border-amber-300 bg-amber-50 p-6 text-amber-900 dark:border-amber-800 dark:bg-amber-950/50 dark:text-amber-200">
        <div className="flex items-center gap-3">
          <ShieldAlert className="h-6 w-6 shrink-0" />
          <div>
            <h1 className="text-lg font-bold">Panel Administratora (wymagana rola Admin)</h1>
            <p className="text-sm">Zaloguj się na konto z rolą Administratora w zakładce Account &amp; Auth.</p>
          </div>
        </div>
      </div>
    );
  }

  const activeError =
    createAction.errorMessage ||
    toggleActiveAction.errorMessage ||
    changeRoleAction.errorMessage ||
    deleteAction.errorMessage ||
    moderateAvatarAction.errorMessage;

  const onCreateSubmit = (e: FormEvent) => {
    e.preventDefault();
    void createAction.execute();
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="flex items-center gap-3">
          <ShieldCheck className="h-6 w-6 text-indigo-600 dark:text-indigo-400" />
          <div>
            <h1 className="text-xl font-bold">Panel Administratora</h1>
            <p className="text-sm text-slate-600 dark:text-slate-400">
              Zarządzanie użytkownikami (CRUD + RBAC), moderacja zasobów oraz monitoring zadań ingestu.
            </p>
          </div>
        </div>
        <div className="flex gap-2">
          <button
            type="button"
            onClick={() => setTab("users")}
            className={`rounded-lg px-3 py-1.5 text-sm font-medium ${
              tab === "users" ? "bg-indigo-600 text-white" : "border border-slate-300 dark:border-slate-700"
            }`}
          >
            Użytkownicy
          </button>
          <button
            type="button"
            onClick={() => setTab("ingest")}
            className={`inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-sm font-medium ${
              tab === "ingest" ? "bg-indigo-600 text-white" : "border border-slate-300 dark:border-slate-700"
            }`}
          >
            <Activity className="h-4 w-4" /> Ingest Steam / .dem
          </button>
        </div>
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

      {tab === "users" && (
        <div className="space-y-6">
          <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
            <h2 className="mb-3 flex items-center gap-2 text-base font-semibold">
              <UserPlus className="h-4 w-4 text-indigo-600" /> Dodaj użytkownika
            </h2>
            <AppForm onSubmit={onCreateSubmit} className="grid gap-3 sm:grid-cols-4">
              <input
                type="email"
                placeholder="email@sniperkoza.local"
                value={newEmail}
                onChange={(e) => setNewEmail(e.target.value)}
                className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
              <input
                type="password"
                placeholder="Hasło (min. 8 znaków)"
                value={newPassword}
                onChange={(e) => setNewPassword(e.target.value)}
                className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
              <select
                value={newRole}
                onChange={(e) => setNewRole(e.target.value)}
                className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                <option value="Player">Player</option>
                <option value="Leader">Leader</option>
                <option value="Admin">Admin</option>
              </select>
              <ActionButton type="submit" isPending={createAction.isPending}>
                Utwórz konto
              </ActionButton>
            </AppForm>
          </section>

          <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
            <div className="mb-4 grid gap-3 sm:grid-cols-5">
              <input
                type="search"
                placeholder="Szukaj e-mail lub SteamID..."
                value={search}
                onChange={(e) => {
                  setSearch(e.target.value);
                  setPage(1);
                }}
                className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm sm:col-span-2 dark:border-slate-700 dark:bg-slate-950"
              />
              <select
                value={roleFilter}
                onChange={(e) => {
                  setRoleFilter(e.target.value);
                  setPage(1);
                }}
                className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                <option value="">Wszystkie role</option>
                <option value="Admin">Admin</option>
                <option value="Leader">Leader</option>
                <option value="Player">Player</option>
              </select>
              <select
                value={activeFilter}
                onChange={(e) => {
                  setActiveFilter(e.target.value);
                  setPage(1);
                }}
                className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                <option value="">Dowolny status</option>
                <option value="true">Aktywne</option>
                <option value="false">Zablokowane</option>
              </select>
              <select
                value={`${sortBy}:${sortDir}`}
                onChange={(e) => {
                  const [sb, sd] = e.target.value.split(":");
                  setSortBy(sb);
                  setSortDir(sd);
                }}
                className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                <option value="createdAt:desc">Najnowsze</option>
                <option value="email:asc">E-mail A–Z</option>
                <option value="role:asc">Rola A–Z</option>
              </select>
            </div>

            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="border-b border-slate-200 text-xs uppercase text-slate-500 dark:border-slate-800">
                  <tr>
                    <th className="py-2 pr-3">E-mail</th>
                    <th className="py-2 pr-3">Rola</th>
                    <th className="py-2 pr-3">Status</th>
                    <th className="py-2 pr-3">Steam / 2FA</th>
                    <th className="py-2 text-right">Akcje</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-200 dark:divide-slate-800">
                  {usersPage?.items.map((u) => (
                    <tr key={u.id}>
                      <td className="py-3 pr-3 font-medium">{u.email}</td>
                      <td className="py-3 pr-3">
                        <select
                          value={u.role}
                          disabled={u.id === user.id || changeRoleAction.isPending}
                          onChange={(e) => void changeRoleAction.execute(u.id, e.target.value)}
                          className="rounded border border-slate-300 bg-white px-2 py-1 text-xs dark:border-slate-700 dark:bg-slate-950"
                        >
                          <option value="Player">Player</option>
                          <option value="Leader">Leader</option>
                          <option value="Admin">Admin</option>
                        </select>
                      </td>
                      <td className="py-3 pr-3">
                        <span
                          className={`rounded-full px-2 py-0.5 text-xs font-medium ${
                            u.isActive
                              ? "bg-emerald-100 text-emerald-800 dark:bg-emerald-950 dark:text-emerald-300"
                              : "bg-rose-100 text-rose-800 dark:bg-rose-950 dark:text-rose-300"
                          }`}
                        >
                          {u.isActive ? "Aktywne" : "Zablokowane"}
                        </span>
                      </td>
                      <td className="py-3 pr-3 text-xs text-slate-600 dark:text-slate-400">
                        {u.steamLinked ? u.steamId64 : "brak Steam"} · {u.totpEnabled ? "2FA ON" : "2FA OFF"}
                      </td>
                      <td className="py-3 text-right">
                        <div className="inline-flex gap-1.5">
                          {u.avatarUrl && (
                            <ActionButton
                              type="button"
                              variant="secondary"
                              isPending={moderateAvatarAction.isPending}
                              onClick={() => void moderateAvatarAction.execute(u.id)}
                            >
                              Usuń avatar
                            </ActionButton>
                          )}
                          <ActionButton
                            type="button"
                            variant="secondary"
                            disabled={u.id === user.id}
                            isPending={toggleActiveAction.isPending}
                            onClick={() => void toggleActiveAction.execute(u.id, !u.isActive)}
                          >
                            {u.isActive ? "Zablokuj" : "Odblokuj"}
                          </ActionButton>
                          <ActionButton
                            type="button"
                            variant="danger"
                            disabled={u.id === user.id}
                            isPending={deleteAction.isPending}
                            onClick={() => void deleteAction.execute(u.id)}
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </ActionButton>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            {usersPage && (
              <div className="mt-4 flex items-center justify-between text-xs text-slate-500">
                <span>Łącznie: {usersPage.totalCount}</span>
                <div className="flex gap-2">
                  <ActionButton type="button" variant="secondary" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                    Poprzednia
                  </ActionButton>
                  <ActionButton
                    type="button"
                    variant="secondary"
                    disabled={page * usersPage.pageSize >= usersPage.totalCount}
                    onClick={() => setPage((p) => p + 1)}
                  >
                    Następna
                  </ActionButton>
                </div>
              </div>
            )}
          </section>
        </div>
      )}

      {tab === "ingest" && (
        <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <div className="mb-4 flex flex-wrap gap-3">
            <input
              type="search"
              placeholder="Szukaj SteamID64 lub MatchID..."
              value={jobSearch}
              onChange={(e) => {
                setJobSearch(e.target.value);
                setJobPage(1);
              }}
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
            />
            <select
              value={jobStatus}
              onChange={(e) => {
                setJobStatus(e.target.value);
                setJobPage(1);
              }}
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
            >
              <option value="">Wszystkie statusy</option>
              <option value="Queued">Queued</option>
              <option value="Parsing">Parsing</option>
              <option value="Completed">Completed</option>
              <option value="ExpiredReplay">ExpiredReplay</option>
              <option value="Failed">Failed</option>
            </select>
          </div>

          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-200 text-xs uppercase text-slate-500 dark:border-slate-800">
                <tr>
                  <th className="py-2 pr-3">SteamID64</th>
                  <th className="py-2 pr-3">MatchID</th>
                  <th className="py-2 pr-3">Źródło</th>
                  <th className="py-2 pr-3">Status</th>
                  <th className="py-2">Błąd / Aktualizacja</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200 dark:divide-slate-800">
                {jobsPage?.items.map((job) => (
                  <tr key={job.id}>
                    <td className="py-2.5 pr-3 font-mono text-xs">{job.steamId64}</td>
                    <td className="py-2.5 pr-3 font-mono text-xs">{job.matchId ?? "—"}</td>
                    <td className="py-2.5 pr-3">{job.sourceType}</td>
                    <td className="py-2.5 pr-3 font-semibold">{job.status}</td>
                    <td className="py-2.5 text-xs text-slate-500">
                      {job.errorMessage ?? new Date(job.updatedAtUtc).toLocaleString()}
                    </td>
                  </tr>
                ))}
                {jobsPage && jobsPage.items.length === 0 && (
                  <tr>
                    <td colSpan={5} className="py-6 text-center text-slate-500">
                      Brak zadań ingestu spełniających kryteria.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </section>
      )}
    </div>
  );
}
