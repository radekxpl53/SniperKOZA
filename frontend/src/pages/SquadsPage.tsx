import { PlusCircle, Trash2, Upload, UserMinus, UserPlus, Users } from "lucide-react";
import { useCallback, useEffect, useMemo, useState, type ChangeEvent, type FormEvent } from "react";
import { ActionButton } from "../components/ui/ActionButton";
import { AppForm } from "../components/ui/AppForm";
import { useAuth } from "../context/AuthContext";
import { useAsyncAction } from "../hooks/useAsyncAction";
import { API_BASE_URL } from "../services/identityApi";
import {
  addSquadMember,
  createSquad,
  deleteSquad,
  deleteSquadLogo,
  fetchSquads,
  removeSquadMember,
  updateSquad,
  updateSquadMember,
  uploadSquadLogo
} from "../services/squadsApi";
import type { Squad } from "../types/adminSquads";

const TACTICAL_ROLES = ["IGL", "Entry", "AWPer", "Support", "Anchor", "Lurker", "Flex"];

export function SquadsPage() {
  const { accessToken, user } = useAuth();
  const [squads, setSquads] = useState<Squad[]>([]);
  const [notice, setNotice] = useState<string | null>(null);

  // SFWP po stronie frontendu dla zasobu Squad
  const [search, setSearch] = useState("");
  const [openSlotsOnly, setOpenSlotsOnly] = useState(false);
  const [sortBy, setSortBy] = useState<"updated" | "name" | "members">("updated");
  const [page, setPage] = useState(1);
  const pageSize = 4;

  // tworzenie squadu
  const [name, setName] = useState("");
  const [tag, setTag] = useState("");
  const [targetRank, setTargetRank] = useState("");
  const [description, setDescription] = useState("");

  // dodawanie członka do wybranego squadu
  const [memberUserId, setMemberUserId] = useState("33333333-3333-3333-3333-333333333333");
  const [memberDisplayName, setMemberDisplayName] = useState("");
  const [memberRole, setMemberRole] = useState("Entry");

  // edycja nazwy / logo wybranego squadu
  const [editingSquadId, setEditingSquadId] = useState<string | null>(null);
  const [editName, setEditName] = useState("");
  const [editRank, setEditRank] = useState("");
  const [logoFiles, setLogoFiles] = useState<Record<string, File | null>>({});

  const loadSquads = useCallback(async () => {
    const data = await fetchSquads();
    setSquads(data);
  }, []);

  useEffect(() => {
    void loadSquads();
  }, [loadSquads]);

  const filteredSquads = useMemo(() => {
    const term = search.trim().toLowerCase();
    const list = squads.filter((s) => {
      if (openSlotsOnly && s.memberCount >= 5) return false;
      if (!term) return true;
      return (
        s.name.toLowerCase().includes(term) ||
        (s.tag?.toLowerCase().includes(term) ?? false) ||
        (s.targetRank?.toLowerCase().includes(term) ?? false)
      );
    });

    list.sort((a, b) => {
      if (sortBy === "name") return a.name.localeCompare(b.name);
      if (sortBy === "members") return b.memberCount - a.memberCount;
      return new Date(b.updatedAtUtc).getTime() - new Date(a.updatedAtUtc).getTime();
    });

    return list;
  }, [squads, search, openSlotsOnly, sortBy]);

  const totalPages = Math.max(1, Math.ceil(filteredSquads.length / pageSize));
  const pagedSquads = filteredSquads.slice((page - 1) * pageSize, page * pageSize);

  const createAction = useAsyncAction(async () => {
    if (!accessToken) return;
    setNotice(null);
    await createSquad(accessToken, {
      name,
      tag: tag || undefined,
      targetRank: targetRank || undefined,
      description: description || undefined,
      captainDisplayName: user?.email.split("@")[0]
    });
    setName("");
    setTag("");
    setTargetRank("");
    setDescription("");
    setNotice("Squad został utworzony.");
    await loadSquads();
  });

  const updateAction = useAsyncAction(async (squadId: string) => {
    if (!accessToken) return;
    setNotice(null);
    await updateSquad(accessToken, squadId, { name: editName, targetRank: editRank });
    setEditingSquadId(null);
    setNotice("Dane squadu zapisane.");
    await loadSquads();
  });

  const deleteAction = useAsyncAction(async (squadId: string) => {
    if (!accessToken) return;
    setNotice(null);
    await deleteSquad(accessToken, squadId);
    setNotice("Squad został usunięty.");
    await loadSquads();
  });

  const addMemberAction = useAsyncAction(async (squadId: string) => {
    if (!accessToken) return;
    setNotice(null);
    await addSquadMember(accessToken, squadId, {
      userId: memberUserId,
      displayName: memberDisplayName,
      tacticalRole: memberRole
    });
    setMemberDisplayName("");
    setNotice("Dodano gracza do składu.");
    await loadSquads();
  });

  const changeMemberRoleAction = useAsyncAction(async (squadId: string, memberId: string, tacticalRole: string) => {
    if (!accessToken) return;
    setNotice(null);
    await updateSquadMember(accessToken, squadId, memberId, { tacticalRole });
    setNotice(`Zmieniono rolę taktyczną na ${tacticalRole}.`);
    await loadSquads();
  });

  const removeMemberAction = useAsyncAction(async (squadId: string, memberId: string) => {
    if (!accessToken) return;
    setNotice(null);
    await removeSquadMember(accessToken, squadId, memberId);
    setNotice("Usunięto członka ze składu.");
    await loadSquads();
  });

  const uploadLogoAction = useAsyncAction(async (squadId: string) => {
    const file = logoFiles[squadId];
    if (!accessToken || !file) return;
    setNotice(null);
    await uploadSquadLogo(accessToken, squadId, file);
    setLogoFiles((prev) => ({ ...prev, [squadId]: null }));
    setNotice("Logo squadu zapisane.");
    await loadSquads();
  });

  const deleteLogoAction = useAsyncAction(async (squadId: string) => {
    if (!accessToken) return;
    setNotice(null);
    await deleteSquadLogo(accessToken, squadId);
    setNotice("Logo squadu usunięte.");
    await loadSquads();
  });

  const canCreate = user?.role === "Leader" || user?.role === "Admin";
  const activeError =
    createAction.errorMessage ||
    updateAction.errorMessage ||
    deleteAction.errorMessage ||
    addMemberAction.errorMessage ||
    changeMemberRoleAction.errorMessage ||
    removeMemberAction.errorMessage ||
    uploadLogoAction.errorMessage ||
    deleteLogoAction.errorMessage;

  const onSubmit = (fn: () => Promise<unknown>) => (e: FormEvent) => {
    e.preventDefault();
    void fn();
  };

  return (
    <div className="space-y-6">
      <div className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="flex items-center gap-3">
          <Users className="h-6 w-6 text-indigo-600 dark:text-indigo-400" />
          <div>
            <h1 className="text-xl font-bold">Zespoły 5v5 (Squads)</h1>
            <p className="text-sm text-slate-600 dark:text-slate-400">
              CRUD squadów, zarządzanie 5-osobowym składem (/squads/&#123;id&#125;/members), dynamiczne logo oraz SFWP po stronie frontendu.
            </p>
          </div>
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

      {canCreate && (
        <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <h2 className="mb-3 flex items-center gap-2 text-base font-semibold">
            <PlusCircle className="h-4 w-4 text-indigo-600" /> Nowy Squad (Lider / Admin)
          </h2>
          <AppForm onSubmit={onSubmit(createAction.execute)} className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <input
              type="text"
              placeholder="Nazwa squadu"
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
            />
            <input
              type="text"
              placeholder="Tag (np. SKZA)"
              value={tag}
              onChange={(e) => setTag(e.target.value)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
            />
            <input
              type="text"
              placeholder="Docelowa ranga (np. 15000+)"
              value={targetRank}
              onChange={(e) => setTargetRank(e.target.value)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
            />
            <ActionButton type="submit" isPending={createAction.isPending}>
              Utwórz squad
            </ActionButton>
            <input
              type="text"
              placeholder="Krótki opis i styl gry..."
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm sm:col-span-2 lg:col-span-4 dark:border-slate-700 dark:bg-slate-950"
            />
          </AppForm>
        </section>
      )}

      <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-center gap-3">
          <input
            type="search"
            placeholder="Szukaj nazwy, tagu lub rangi..."
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
            className="min-w-64 flex-1 rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
          />
          <label className="inline-flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={openSlotsOnly}
              onChange={(e) => {
                setOpenSlotsOnly(e.target.checked);
                setPage(1);
              }}
            />
            Tylko z wolnym slotem (&lt; 5)
          </label>
          <select
            value={sortBy}
            onChange={(e) => setSortBy(e.target.value as "updated" | "name" | "members")}
            className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
          >
            <option value="updated">Ostatnio aktualizowane</option>
            <option value="name">Nazwa A–Z</option>
            <option value="members">Liczba graczy</option>
          </select>
        </div>

        <div className="grid gap-4 lg:grid-cols-2">
          {pagedSquads.map((squad) => {
            const canManage = user && (user.role === "Admin" || user.id === squad.leaderId);

            return (
              <article key={squad.id} className="space-y-4 rounded-xl border border-slate-200 p-5 dark:border-slate-800">
                <div className="flex items-start justify-between gap-3">
                  <div className="flex items-center gap-3">
                    {squad.logoUrl && (
                      <img
                        src={`${API_BASE_URL}${squad.logoUrl}`}
                        alt={`Logo ${squad.name}`}
                        className="max-h-16 w-auto rounded-lg border border-slate-200 object-contain dark:border-slate-700"
                      />
                    )}
                    <div>
                      <h3 className="text-lg font-bold">
                        {squad.tag ? `[${squad.tag}] ` : ""}
                        {squad.name}
                      </h3>
                      <p className="text-xs text-slate-500">
                        {squad.targetRank ?? "Dowolna ranga"} · Skład: {squad.memberCount}/5
                      </p>
                    </div>
                  </div>
                  {canManage && (
                    <div className="flex gap-1.5">
                      <ActionButton
                        type="button"
                        variant="secondary"
                        onClick={() => {
                          setEditingSquadId(editingSquadId === squad.id ? null : squad.id);
                          setEditName(squad.name);
                          setEditRank(squad.targetRank ?? "");
                        }}
                      >
                        Edytuj
                      </ActionButton>
                      <ActionButton
                        type="button"
                        variant="danger"
                        isPending={deleteAction.isPending}
                        onClick={() => void deleteAction.execute(squad.id)}
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </ActionButton>
                    </div>
                  )}
                </div>

                {squad.description && <p className="text-sm text-slate-600 dark:text-slate-300">{squad.description}</p>}

                {editingSquadId === squad.id && canManage && (
                  <AppForm onSubmit={onSubmit(() => updateAction.execute(squad.id))} className="grid gap-2 sm:grid-cols-3">
                    <input
                      type="text"
                      value={editName}
                      onChange={(e) => setEditName(e.target.value)}
                      className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-sm dark:border-slate-700 dark:bg-slate-950"
                    />
                    <input
                      type="text"
                      value={editRank}
                      onChange={(e) => setEditRank(e.target.value)}
                      placeholder="Ranga"
                      className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-sm dark:border-slate-700 dark:bg-slate-950"
                    />
                    <ActionButton type="submit" isPending={updateAction.isPending}>
                      Zapisz
                    </ActionButton>
                  </AppForm>
                )}

                {canManage && (
                  <div className="flex flex-wrap items-center gap-2 border-t border-slate-200 pt-3 text-xs dark:border-slate-800">
                    <input
                      type="file"
                      accept=".png,.jpg,.jpeg,.webp"
                      onChange={(e: ChangeEvent<HTMLInputElement>) =>
                        setLogoFiles((prev) => ({ ...prev, [squad.id]: e.target.files?.[0] ?? null }))
                      }
                      className="max-w-52 text-xs"
                    />
                    <ActionButton
                      type="button"
                      variant="secondary"
                      disabled={!logoFiles[squad.id]}
                      isPending={uploadLogoAction.isPending}
                      onClick={() => void uploadLogoAction.execute(squad.id)}
                    >
                      <Upload className="h-3.5 w-3.5" /> Logo
                    </ActionButton>
                    {squad.logoUrl && (
                      <ActionButton
                        type="button"
                        variant="danger"
                        isPending={deleteLogoAction.isPending}
                        onClick={() => void deleteLogoAction.execute(squad.id)}
                      >
                        Usuń logo
                      </ActionButton>
                    )}
                  </div>
                )}

                <div className="space-y-2 border-t border-slate-200 pt-3 dark:border-slate-800">
                  <div className="text-xs font-semibold uppercase text-slate-500">Członkowie ({squad.memberCount}/5)</div>
                  {squad.members.map((m) => (
                    <div key={m.id} className="flex items-center justify-between gap-2 text-sm">
                      <span>
                        {m.displayName} {m.isCaptain ? "(Kapitan)" : ""}
                      </span>
                      <div className="flex items-center gap-2">
                        {canManage ? (
                          <select
                            value={m.tacticalRole}
                            onChange={(e) => void changeMemberRoleAction.execute(squad.id, m.id, e.target.value)}
                            className="rounded border border-slate-300 bg-white px-2 py-0.5 text-xs dark:border-slate-700 dark:bg-slate-950"
                          >
                            {TACTICAL_ROLES.map((r) => (
                              <option key={r} value={r}>
                                {r}
                              </option>
                            ))}
                          </select>
                        ) : (
                          <span className="rounded bg-slate-100 px-2 py-0.5 text-xs dark:bg-slate-800">{m.tacticalRole}</span>
                        )}
                        {canManage && !m.isCaptain && (
                          <button
                            type="button"
                            onClick={() => void removeMemberAction.execute(squad.id, m.id)}
                            className="text-rose-600 hover:text-rose-500"
                            title="Usuń ze składu"
                          >
                            <UserMinus className="h-4 w-4" />
                          </button>
                        )}
                      </div>
                    </div>
                  ))}

                  {canManage && squad.memberCount < 5 && (
                    <AppForm onSubmit={onSubmit(() => addMemberAction.execute(squad.id))} className="mt-2 grid gap-2 sm:grid-cols-4">
                      <input
                        type="text"
                        placeholder="UUID gracza"
                        value={memberUserId}
                        onChange={(e) => setMemberUserId(e.target.value)}
                        className="rounded-lg border border-slate-300 bg-white px-2 py-1 text-xs dark:border-slate-700 dark:bg-slate-950"
                      />
                      <input
                        type="text"
                        placeholder="Nick w grze"
                        value={memberDisplayName}
                        onChange={(e) => setMemberDisplayName(e.target.value)}
                        className="rounded-lg border border-slate-300 bg-white px-2 py-1 text-xs dark:border-slate-700 dark:bg-slate-950"
                      />
                      <select
                        value={memberRole}
                        onChange={(e) => setMemberRole(e.target.value)}
                        className="rounded-lg border border-slate-300 bg-white px-2 py-1 text-xs dark:border-slate-700 dark:bg-slate-950"
                      >
                        {TACTICAL_ROLES.map((r) => (
                          <option key={r} value={r}>
                            {r}
                          </option>
                        ))}
                      </select>
                      <ActionButton type="submit" variant="secondary" isPending={addMemberAction.isPending}>
                        <UserPlus className="h-3.5 w-3.5" /> Dodaj
                      </ActionButton>
                    </AppForm>
                  )}
                </div>
              </article>
            );
          })}
        </div>

        <div className="flex items-center justify-between text-xs text-slate-500">
          <span>
            Strona {page} z {totalPages} (wyników: {filteredSquads.length})
          </span>
          <div className="flex gap-2">
            <ActionButton type="button" variant="secondary" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
              Poprzednia
            </ActionButton>
            <ActionButton type="button" variant="secondary" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>
              Następna
            </ActionButton>
          </div>
        </div>
      </section>
    </div>
  );
}
