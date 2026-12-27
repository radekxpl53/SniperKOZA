import { Crosshair, FileDown, Flame, Plus, Search, Sparkles, Trash2 } from "lucide-react";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import { ActionButton } from "../components/ui/ActionButton";
import { AppForm } from "../components/ui/AppForm";
import { LoadingOverlay } from "../components/ui/LoadingOverlay";
import { useAuth } from "../context/AuthContext";
import { useAsyncAction } from "../hooks/useAsyncAction";
import {
  createLfgPost,
  deleteLfgPost,
  fetchLfgMatches,
  fetchLfgPosts,
  getLfgPdfReportUrl,
  purchaseAddon,
  seedLfgPosts,
  updateLfgPost
} from "../services/billingLfgApi";
import { fetchSquads } from "../services/squadsApi";
import type { Squad } from "../types/adminSquads";
import type {
  AddonType,
  LfgMatchmakingResponse,
  LfgPost,
  PagedResult
} from "../types/billingLfg";

const ROLES = ["Entry", "Support", "Anchor", "AWPer", "IGL", "Flex"];
const MAPS = ["Mirage", "Inferno", "Ancient", "Anubis", "Nuke", "Dust2", "Vertigo", "Train"];

export function LfgPage() {
  const { accessToken, user } = useAuth();

  const [postsPage, setPostsPage] = useState<PagedResult<LfgPost>>({
    items: [],
    page: 1,
    pageSize: 8,
    totalCount: 0,
    totalPages: 0
  });
  const [squads, setSquads] = useState<Squad[]>([]);
  const [selectedMatchmaking, setSelectedMatchmaking] = useState<LfgMatchmakingResponse | null>(null);
  const [editingPostId, setEditingPostId] = useState<string | null>(null);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);

  const [search, setSearch] = useState("");
  const [desiredRoleFilter, setDesiredRoleFilter] = useState("");
  const [mapFilter, setMapFilter] = useState("");
  const [minRankFilter, setMinRankFilter] = useState("");
  const [promotedFilter, setPromotedFilter] = useState("");
  const [sortBy, setSortBy] = useState("createdAtUtc");
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">("desc");
  const [page, setPage] = useState(1);

  const [formSquadId, setFormSquadId] = useState("");
  const [formTitle, setFormTitle] = useState("");
  const [formDescription, setFormDescription] = useState("");
  const [formDesiredRole, setFormDesiredRole] = useState("Entry");
  const [formMinRank, setFormMinRank] = useState("15000");
  const [formMaps, setFormMaps] = useState("Mirage, Inferno, Ancient");
  const [formIsActive, setFormIsActive] = useState(true);
  const [boostType, setBoostType] = useState<AddonType>("LfgPromotion24h");

  const loadPosts = useCallback(async () => {
    const data = await fetchLfgPosts({
      page,
      pageSize: 8,
      sortBy,
      sortDirection,
      desiredRole: desiredRoleFilter || undefined,
      map: mapFilter || undefined,
      minRank: minRankFilter || undefined,
      isPromoted: promotedFilter || undefined,
      search: search || undefined
    });
    setPostsPage(data);
  }, [page, sortBy, sortDirection, desiredRoleFilter, mapFilter, minRankFilter, promotedFilter, search]);

  const loadAction = useAsyncAction(loadPosts);
  const seedAction = useAsyncAction(async () => {
    const res = await seedLfgPosts(45);
    setStatusMessage(`Seeded ${res.postsCreated} LFG recruitment posts.`);
    await loadPosts();
  });

  const matchAction = useAsyncAction(async (postId: string) => {
    const res = await fetchLfgMatches(postId, 8);
    setSelectedMatchmaking(res);
  });

  const submitFormAction = useAsyncAction(async () => {
    if (!accessToken) {
      setStatusMessage("Sign in as a squad leader or administrator to publish or edit LFG posts.");
      return;
    }

    const parsedMaps = formMaps
      .split(",")
      .map((m) => m.trim())
      .filter((m) => m.length > 0);

    if (editingPostId) {
      await updateLfgPost(accessToken, editingPostId, {
        title: formTitle,
        description: formDescription,
        desiredRole: formDesiredRole,
        minRank: Number(formMinRank),
        preferredMaps: parsedMaps,
        isActive: formIsActive
      });
      setStatusMessage("Updated LFG recruitment post.");
      setEditingPostId(null);
    } else {
      await createLfgPost(accessToken, {
        squadId: formSquadId,
        title: formTitle,
        description: formDescription,
        desiredRole: formDesiredRole,
        minRank: Number(formMinRank),
        preferredMaps: parsedMaps
      });
      setStatusMessage("Published new LFG recruitment post.");
    }

    setFormTitle("");
    setFormDescription("");
    await loadPosts();
  });

  const deleteAction = useAsyncAction(async (postId: string) => {
    if (!accessToken) {
      return;
    }
    await deleteLfgPost(accessToken, postId);
    setStatusMessage("Deleted LFG post.");
    if (selectedMatchmaking?.lfgPostId === postId) {
      setSelectedMatchmaking(null);
    }
    await loadPosts();
  });

  const promoteAction = useAsyncAction(async (postId: string) => {
    if (!user) {
      setStatusMessage("Sign in to promote an LFG post from your PLN wallet.");
      return;
    }
    const res = await purchaseAddon(user.id, {
      addonType: boostType,
      lfgPostId: postId,
      idempotencyKey: `lfg-boost-${postId}-${Date.now()}`
    });
    setStatusMessage(
      `Promoted LFG post using ${res.addon.addonType} for ${res.finalPricePln.toFixed(2)} PLN.`
    );
    await loadPosts();
  });

  useEffect(() => {
    void loadAction.execute();
  }, [loadAction.execute]);

  useEffect(() => {
    fetchSquads()
      .then((list) => {
        setSquads(list);
        if (list.length > 0) {
          setFormSquadId((prev) => prev || list[0].id);
        }
      })
      .catch(() => {});
  }, []);

  const startEdit = (post: LfgPost) => {
    setEditingPostId(post.id);
    setFormSquadId(post.squadId);
    setFormTitle(post.title);
    setFormDescription(post.description);
    setFormDesiredRole(post.desiredRole);
    setFormMinRank(String(post.minRank));
    setFormMaps(post.preferredMaps.join(", "));
    setFormIsActive(post.isActive);
  };

  const handleFormSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void submitFormAction.execute();
  };

  const activeError =
    loadAction.errorMessage ||
    seedAction.errorMessage ||
    matchAction.errorMessage ||
    submitFormAction.errorMessage ||
    deleteAction.errorMessage ||
    promoteAction.errorMessage;

  const isBusy =
    loadAction.isPending ||
    seedAction.isPending ||
    matchAction.isPending ||
    submitFormAction.isPending ||
    deleteAction.isPending ||
    promoteAction.isPending;

  return (
    <div className="space-y-6">
      <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div>
            <div className="flex items-center gap-2">
              <Crosshair className="h-5 w-5 text-indigo-600 dark:text-indigo-400" />
              <h1 className="text-2xl font-bold tracking-tight">LFG Recruitment Board</h1>
            </div>
            <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">
              Browse active 5-stack recruitment listings, filter by tactical role and Premier rank,
              and rank candidates using Fuzzy C-Means profiles.
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <select
              value={boostType}
              onChange={(event) => setBoostType(event.target.value as AddonType)}
              aria-label="Promotion duration"
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs font-medium dark:border-slate-700 dark:bg-slate-950"
            >
              <option value="LfgPromotion24h">Boost 24h (15 PLN)</option>
              <option value="LfgPromotion72h">Boost 72h (35 PLN)</option>
              <option value="LfgPromotion7d">Boost 7d (65 PLN)</option>
            </select>
            <ActionButton
              variant="secondary"
              isPending={seedAction.isPending}
              onClick={() => void seedAction.execute()}
            >
              Seed Sample LFG Posts
            </ActionButton>
          </div>
        </div>
      </section>

      <LoadingOverlay visible={isBusy} />

      {statusMessage && (
        <div className="rounded-xl border border-emerald-300 bg-emerald-50 px-4 py-3 text-sm text-emerald-900 dark:border-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-200">
          {statusMessage}
        </div>
      )}

      {activeError && (
        <div className="rounded-xl border border-rose-300 bg-rose-50 px-4 py-3 text-sm text-rose-900 dark:border-rose-800 dark:bg-rose-950/60 dark:text-rose-200">
          {activeError}
        </div>
      )}

      <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-xs dark:border-slate-800 dark:bg-slate-900">
        <div className="grid gap-3 md:grid-cols-3 lg:grid-cols-6">
          <div className="relative md:col-span-2">
            <Search className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-slate-400" />
            <input
              type="text"
              value={search}
              onChange={(event) => {
                setSearch(event.target.value);
                setPage(1);
              }}
              placeholder="Search title, squad, description..."
              className="w-full rounded-lg border border-slate-300 bg-white py-2 pr-3 pl-9 text-sm dark:border-slate-700 dark:bg-slate-950"
            />
          </div>

          <select
            value={desiredRoleFilter}
            onChange={(event) => {
              setDesiredRoleFilter(event.target.value);
              setPage(1);
            }}
            aria-label="Filter by role"
            className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
          >
            <option value="">All Roles</option>
            {ROLES.map((role) => (
              <option key={role} value={role}>
                {role}
              </option>
            ))}
          </select>

          <select
            value={mapFilter}
            onChange={(event) => {
              setMapFilter(event.target.value);
              setPage(1);
            }}
            aria-label="Filter by map"
            className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
          >
            <option value="">All Maps</option>
            {MAPS.map((map) => (
              <option key={map} value={map}>
                {map}
              </option>
            ))}
          </select>

          <input
            type="number"
            value={minRankFilter}
            onChange={(event) => {
              setMinRankFilter(event.target.value);
              setPage(1);
            }}
            placeholder="Min Premier"
            className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
          />

          <select
            value={`${sortBy}:${sortDirection}:${promotedFilter}`}
            onChange={(event) => {
              const [nextSort, nextDir, nextPromoted] = event.target.value.split(":");
              setSortBy(nextSort);
              setSortDirection(nextDir as "asc" | "desc");
              setPromotedFilter(nextPromoted);
              setPage(1);
            }}
            aria-label="Sort listings"
            className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
          >
            <option value="createdAtUtc:desc:">Newest First</option>
            <option value="createdAtUtc:asc:">Oldest First</option>
            <option value="minRank:desc:">Highest Rank</option>
            <option value="minRank:asc:">Lowest Rank</option>
            <option value="createdAtUtc:desc:true">Promoted Only</option>
          </select>
        </div>
      </section>

      <div className="grid gap-6 lg:grid-cols-3">
        <section className="space-y-4 lg:col-span-2">
          {postsPage.items.length === 0 ? (
            <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-8 text-center text-sm text-slate-500 dark:border-slate-700 dark:bg-slate-900">
              No LFG listings matched your filters. Seed sample listings or publish a new post.
            </div>
          ) : (
            postsPage.items.map((post) => {
              const canManage =
                Boolean(user) && (user?.role === "Admin" || user?.id === post.authorUserId);
              return (
                <article
                  key={post.id}
                  className={`rounded-2xl border p-5 shadow-xs transition-colors ${
                    post.isPromoted
                      ? "border-amber-400 bg-amber-50/40 dark:border-amber-500/60 dark:bg-amber-950/20"
                      : "border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900"
                  }`}
                >
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="rounded-full bg-indigo-100 px-2.5 py-0.5 text-xs font-semibold text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
                          {post.desiredRole}
                        </span>
                        <span className="rounded-full bg-slate-100 px-2.5 py-0.5 font-mono text-xs text-slate-700 dark:bg-slate-800 dark:text-slate-300">
                          {post.minRank}+ Premier
                        </span>
                        {post.isPromoted && (
                          <span className="inline-flex items-center gap-1 rounded-full bg-amber-200 px-2.5 py-0.5 text-xs font-semibold text-amber-900 dark:bg-amber-900/60 dark:text-amber-200">
                            <Flame className="h-3 w-3" />
                            Promoted
                          </span>
                        )}
                      </div>
                      <h2 className="mt-2 text-lg font-semibold">{post.title}</h2>
                      <p className="text-xs text-slate-500 dark:text-slate-400">
                        Squad: {post.squadName} | Maps: {post.preferredMaps.join(", ")}
                      </p>
                    </div>

                    <div className="flex flex-wrap items-center gap-2">
                      <ActionButton
                        variant="secondary"
                        isPending={matchAction.isPending}
                        onClick={() => void matchAction.execute(post.id)}
                      >
                        <Sparkles className="h-3.5 w-3.5" />
                        Match FCM
                      </ActionButton>
                      <a
                        href={getLfgPdfReportUrl(post.id)}
                        target="_blank"
                        rel="noreferrer"
                        className="inline-flex items-center gap-1.5 rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs font-medium text-slate-700 hover:bg-slate-100 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200 dark:hover:bg-slate-800"
                      >
                        <FileDown className="h-3.5 w-3.5" />
                        PDF
                      </a>
                    </div>
                  </div>

                  <p className="mt-3 text-sm text-slate-700 dark:text-slate-300">{post.description}</p>

                  <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-slate-200/80 pt-3 dark:border-slate-800">
                    <span className="text-xs text-slate-500 dark:text-slate-400">
                      Posted {new Date(post.createdAtUtc).toLocaleString()}
                    </span>
                    <div className="flex flex-wrap items-center gap-2">
                      {user && (
                        <ActionButton
                          variant="secondary"
                          isPending={promoteAction.isPending}
                          onClick={() => void promoteAction.execute(post.id)}
                        >
                          <Flame className="h-3.5 w-3.5" />
                          Boost Post
                        </ActionButton>
                      )}
                      {canManage && (
                        <>
                          <ActionButton variant="secondary" onClick={() => startEdit(post)}>
                            Edit
                          </ActionButton>
                          <ActionButton
                            variant="danger"
                            isPending={deleteAction.isPending}
                            onClick={() => void deleteAction.execute(post.id)}
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                            Delete
                          </ActionButton>
                        </>
                      )}
                    </div>
                  </div>
                </article>
              );
            })
          )}

          <div className="flex items-center justify-between rounded-xl border border-slate-200 bg-white px-4 py-3 text-sm dark:border-slate-800 dark:bg-slate-900">
            <span>
              Page {postsPage.page} of {Math.max(1, postsPage.totalPages)} ({postsPage.totalCount} total)
            </span>
            <div className="flex gap-2">
              <ActionButton
                variant="secondary"
                disabled={page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
              >
                Previous
              </ActionButton>
              <ActionButton
                variant="secondary"
                disabled={page >= postsPage.totalPages}
                onClick={() => setPage((p) => p + 1)}
              >
                Next
              </ActionButton>
            </div>
          </div>
        </section>

        <aside className="space-y-6">
          <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-xs dark:border-slate-800 dark:bg-slate-900">
            <h2 className="flex items-center gap-2 text-lg font-semibold">
              <Plus className="h-4 w-4 text-indigo-600 dark:text-indigo-400" />
              {editingPostId ? "Edit LFG Listing" : "Publish LFG Listing"}
            </h2>
            <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
              {accessToken
                ? "Forms use novalidate to verify server-side validation."
                : "Sign in as a Squad Leader or Admin to publish listings."}
            </p>

            <AppForm onSubmit={handleFormSubmit} className="mt-4 space-y-3">
              {!editingPostId && (
                <div>
                  <label htmlFor="lfg-squad" className="block text-xs font-medium">
                    Squad
                  </label>
                  <select
                    id="lfg-squad"
                    value={formSquadId}
                    onChange={(event) => setFormSquadId(event.target.value)}
                    className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                  >
                    {squads.length === 0 && <option value="">No squads found</option>}
                    {squads.map((squad) => (
                      <option key={squad.id} value={squad.id}>
                        {squad.name}
                      </option>
                    ))}
                  </select>
                </div>
              )}

              <div>
                <label htmlFor="lfg-title" className="block text-xs font-medium">
                  Title
                </label>
                <input
                  id="lfg-title"
                  type="text"
                  required
                  value={formTitle}
                  onChange={(event) => setFormTitle(event.target.value)}
                  placeholder="Looking for Entry Fragger"
                  className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label htmlFor="lfg-role" className="block text-xs font-medium">
                    Desired Role
                  </label>
                  <select
                    id="lfg-role"
                    value={formDesiredRole}
                    onChange={(event) => setFormDesiredRole(event.target.value)}
                    className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                  >
                    {ROLES.map((role) => (
                      <option key={role} value={role}>
                        {role}
                      </option>
                    ))}
                  </select>
                </div>

                <div>
                  <label htmlFor="lfg-rank" className="block text-xs font-medium">
                    Min Premier
                  </label>
                  <input
                    id="lfg-rank"
                    type="number"
                    required
                    value={formMinRank}
                    onChange={(event) => setFormMinRank(event.target.value)}
                    className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                  />
                </div>
              </div>

              <div>
                <label htmlFor="lfg-maps" className="block text-xs font-medium">
                  Preferred Maps (comma-separated)
                </label>
                <input
                  id="lfg-maps"
                  type="text"
                  required
                  value={formMaps}
                  onChange={(event) => setFormMaps(event.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>

              <div>
                <label htmlFor="lfg-description" className="block text-xs font-medium">
                  Description
                </label>
                <textarea
                  id="lfg-description"
                  rows={3}
                  required
                  value={formDescription}
                  onChange={(event) => setFormDescription(event.target.value)}
                  placeholder="Schedule, expectations, utility setup..."
                  className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </div>

              {editingPostId && (
                <label className="flex items-center gap-2 text-xs font-medium">
                  <input
                    type="checkbox"
                    checked={formIsActive}
                    onChange={(event) => setFormIsActive(event.target.checked)}
                  />
                  Listing Active
                </label>
              )}

              <div className="flex gap-2">
                <ActionButton
                  type="submit"
                  isPending={submitFormAction.isPending}
                  className="w-full"
                >
                  {editingPostId ? "Save Changes" : "Publish LFG"}
                </ActionButton>
                {editingPostId && (
                  <ActionButton
                    type="button"
                    variant="secondary"
                    onClick={() => {
                      setEditingPostId(null);
                      setFormTitle("");
                      setFormDescription("");
                    }}
                  >
                    Cancel
                  </ActionButton>
                )}
              </div>
            </AppForm>
          </section>

          {selectedMatchmaking && (
            <section className="rounded-2xl border border-indigo-200 bg-white p-5 shadow-xs dark:border-indigo-900/60 dark:bg-slate-900">
              <h3 className="flex items-center gap-2 text-base font-semibold">
                <Sparkles className="h-4 w-4 text-indigo-600 dark:text-indigo-400" />
                FCM Candidate Ranking
              </h3>
              <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
                Missing squad roles:{" "}
                {selectedMatchmaking.missingSquadRoles.length > 0
                  ? selectedMatchmaking.missingSquadRoles.join(", ")
                  : "None"}
              </p>

              <div className="mt-3 space-y-3">
                {selectedMatchmaking.candidates.length === 0 ? (
                  <p className="text-xs text-slate-500">
                    No player career FCM profiles available yet.
                  </p>
                ) : (
                  selectedMatchmaking.candidates.map((candidate) => (
                    <div
                      key={candidate.userId}
                      className="rounded-xl border border-slate-200 p-3 text-xs dark:border-slate-800"
                    >
                      <div className="flex items-center justify-between font-semibold">
                        <span>{candidate.dominantTacticalRole}</span>
                        <span className="text-indigo-600 dark:text-indigo-400">
                          {candidate.matchScore.toFixed(1)}% match
                        </span>
                      </div>
                      <p className="mt-1 font-mono text-[11px] text-slate-500">
                        SteamID: {candidate.steamId64} | ADR: {candidate.ema5Adr.toFixed(1)}
                      </p>
                      <p className="mt-1.5 text-slate-600 dark:text-slate-300">
                        {candidate.explanation}
                      </p>
                    </div>
                  ))
                )}
              </div>
            </section>
          )}
        </aside>
      </div>
    </div>
  );
}
