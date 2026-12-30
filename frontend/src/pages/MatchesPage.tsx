import {
  ChevronLeft,
  ChevronRight,
  Database,
  RefreshCw,
  Search,
  Trash2,
  Upload,
  X
} from "lucide-react";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { FcmRadarChart } from "../components/charts/FcmRadarChart";
import { KillHeatmap } from "../components/charts/KillHeatmap";
import { PlayerAnalyticsPanel } from "../components/charts/PlayerAnalyticsPanel";
import { ActionButton } from "../components/ui/ActionButton";
import { AppForm } from "../components/ui/AppForm";
import { LoadingOverlay } from "../components/ui/LoadingOverlay";
import { PlayerAvatar, resolvePlayerDisplayName } from "../components/ui/PlayerAvatar";
import { useAuth } from "../context/AuthContext";
import { useAsyncAction } from "../hooks/useAsyncAction";
import {
  deleteMatch,
  fetchMatchDetail,
  fetchMatches,
  fetchPlayerCareer,
  fetchPlayerMatches,
  predictResearchSynergy,
  recomputePlayerFcm,
  seedMatches,
  triggerSteamSync,
  uploadDemoFile
} from "../services/matchesApi";
import type {
  MatchDetail,
  MatchPlayerStat,
  MatchSummary,
  PagedResult,
  PlayerCareer,
  PlayerMatchHistoryItem
} from "../types/matches";

const MAPS = [
  "de_mirage",
  "de_inferno",
  "de_dust2",
  "de_anubis",
  "de_ancient",
  "de_nuke",
  "de_vertigo",
  "de_overpass"
];

const MAP_IMAGE: Record<string, string> = {
  de_mirage: "/maps/de_mirage.jpg",
  de_inferno: "/maps/de_inferno.jpg",
  de_dust2: "/maps/de_dust2.jpg",
  de_anubis: "/maps/de_anubis.jpg",
  de_ancient: "/maps/de_ancient.jpg",
  de_nuke: "/maps/de_nuke.jpg",
  de_vertigo: "/maps/de_vertigo.jpg",
  de_overpass: "/maps/de_overpass.jpg"
};

const MAP_LABEL: Record<string, string> = {
  de_mirage: "Mirage",
  de_inferno: "Inferno",
  de_dust2: "Dust II",
  de_anubis: "Anubis",
  de_ancient: "Ancient",
  de_nuke: "Nuke",
  de_vertigo: "Vertigo",
  de_overpass: "Overpass"
};

function getMapImage(mapName: string): string {
  return MAP_IMAGE[mapName.toLowerCase()] ?? "/maps/de_mirage.jpg";
}

function getMapLabel(mapName: string): string {
  return MAP_LABEL[mapName.toLowerCase()] ?? mapName.replace(/^de_/, "");
}

function parseMemberships(json: string | null): Record<string, number> {
  if (!json) return {};
  try {
    const parsed = JSON.parse(json) as unknown;
    if (parsed && typeof parsed === "object" && !Array.isArray(parsed)) {
      const out: Record<string, number> = {};
      for (const [k, v] of Object.entries(parsed)) {
        if (typeof v === "number" && Number.isFinite(v)) {
          out[k] = v;
        }
      }
      return out;
    }
  } catch {
    return {};
  }
  return {};
}

function valueTone(value: number, good: number, mid: number): string {
  if (value >= good) return "text-emerald-600 dark:text-[#3fb950]";
  if (value >= mid) return "text-amber-600 dark:text-[#e0a243]";
  return "text-rose-600 dark:text-[#f85149]";
}

function barFill(value: number, good: number, mid: number): string {
  if (value >= good) return "bg-[#3fb950]";
  if (value >= mid) return "bg-[#e0a243]";
  return "bg-[#f85149]";
}

function statusDot(status: string): { dot: string; label: string } {
  const lower = status.toLowerCase();
  if (lower === "parsed") return { dot: "bg-[#3fb950]", label: "Parsed" };
  if (lower === "pending") return { dot: "bg-[#e0a243]", label: "Pending" };
  if (lower === "expiredreplay") return { dot: "bg-[#f85149]", label: "Expired" };
  return { dot: "bg-[#f85149]", label: status };
}

function formatDate(iso: string | null): string {
  if (!iso) return "—";
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return "—";
  return d.toLocaleString("en-GB", {
    day: "2-digit",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit"
  });
}

type ScoreboardSortKey =
  | "impactRating"
  | "kills"
  | "kd"
  | "adr"
  | "kast"
  | "headshotPercent"
  | "entrySuccess"
  | "utilityDamage"
  | "flashAssists"
  | "clutchWinrate";

function sortPlayersList(
  players: MatchPlayerStat[],
  sortKey: ScoreboardSortKey,
  sortDir: "asc" | "desc"
): MatchPlayerStat[] {
  const dir = sortDir === "asc" ? 1 : -1;
  return [...players].sort((a, b) => {
    const val = (p: MatchPlayerStat) =>
      sortKey === "kd" ? (p.deaths > 0 ? p.kills / p.deaths : p.kills) : p[sortKey];
    return (val(a) - val(b)) * dir;
  });
}

function KpiRing({ value, max, color }: { value: number; max: number; color: string }) {
  const pct = Math.max(0, Math.min(1, value / max));
  const r = 17;
  const c = 2 * Math.PI * r;
  return (
    <svg viewBox="0 0 44 44" className="h-11 w-11 shrink-0 -rotate-90">
      <circle cx="22" cy="22" r={r} fill="none" stroke="currentColor" strokeWidth="4" className="text-slate-200 dark:text-[#1e2631]" />
      <circle
        cx="22"
        cy="22"
        r={r}
        fill="none"
        stroke={color}
        strokeWidth="4"
        strokeDasharray={c}
        strokeDashoffset={c * (1 - pct)}
        className="transition-all duration-500"
      />
    </svg>
  );
}

function MatchHighlights({
  players,
  onPickPlayer
}: {
  players: MatchPlayerStat[];
  onPickPlayer: (sid: string) => void;
}) {
  if (players.length === 0) return null;
  const topBy = (fn: (p: MatchPlayerStat) => number) =>
    players.reduce((best, cur) => (fn(cur) > fn(best) ? cur : best), players[0]);

  const cards = [
    { label: "MVP / Impact", p: topBy((p) => p.impactRating), stat: (p: MatchPlayerStat) => p.impactRating.toFixed(2) },
    { label: "Top ADR", p: topBy((p) => p.adr), stat: (p: MatchPlayerStat) => p.adr.toFixed(1) },
    { label: "Opening King", p: topBy((p) => (p.firstKills ?? 0) - (p.firstDeaths ?? 0)), stat: (p: MatchPlayerStat) => `${p.firstKills ?? 0}:${p.firstDeaths ?? 0}` },
    { label: "Best Trader", p: topBy((p) => p.tradeKills ?? 0), stat: (p: MatchPlayerStat) => `${p.tradeKills ?? 0}T` },
    { label: "Clutch Master", p: topBy((p) => p.clutchWinrate), stat: (p: MatchPlayerStat) => `${p.clutchWinrate.toFixed(0)}%` }
  ];

  return (
    <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-5">
      {cards.map((c) => {
        const display = resolvePlayerDisplayName(c.p.steamId64, c.p.personaName);
        return (
          <button
            key={c.label}
            type="button"
            onClick={() => onPickPlayer(c.p.steamId64)}
            className="flex items-center gap-2.5 rounded-md border border-slate-200 bg-slate-50 p-2.5 text-left transition hover:border-[#e0a243]/60 dark:border-[#1e2631] dark:bg-[#0d1117]"
          >
            <PlayerAvatar
              steamId64={c.p.steamId64}
              personaName={c.p.personaName}
              avatarUrl={c.p.avatarUrl}
              size="sm"
            />
            <div className="min-w-0 flex-1">
              <div className="text-[9px] font-semibold tracking-wider text-slate-400 uppercase dark:text-[#6e7681]">
                {c.label}
              </div>
              <div className="truncate text-xs font-bold text-slate-900 dark:text-white">
                {display.name}
              </div>
            </div>
            <div className="text-sm font-black tabular-nums text-[#e0a243]">
              {c.stat(c.p)}
            </div>
          </button>
        );
      })}
    </div>
  );
}

function TeamScoreboard({
  title,
  side,
  players,
  outcome,
  sortKey,
  sortDir,
  onSortChange,
  onPickPlayer
}: {
  title: string;
  side: "CT" | "T";
  players: MatchPlayerStat[];
  outcome: "WIN" | "LOSS" | "DRAW";
  sortKey: ScoreboardSortKey;
  sortDir: "asc" | "desc";
  onSortChange: (key: ScoreboardSortKey) => void;
  onPickPlayer: (sid: string) => void;
}) {
  const isCt = side === "CT";
  const sorted = useMemo(() => sortPlayersList(players, sortKey, sortDir), [players, sortKey, sortDir]);

  const headerBtn = (key: ScoreboardSortKey, label: string) => (
    <th className="px-2.5 py-2 text-right">
      <button
        type="button"
        onClick={() => onSortChange(key)}
        className={`inline-flex items-center gap-0.5 uppercase transition hover:text-slate-900 dark:hover:text-white ${
          sortKey === key ? "font-bold text-[#e0a243]" : ""
        }`}
      >
        <span>{label}</span>
        {sortKey === key && <span>{sortDir === "desc" ? "↓" : "↑"}</span>}
      </button>
    </th>
  );

  return (
    <div className="overflow-hidden rounded-lg border border-slate-200 bg-white dark:border-[#1e2631] dark:bg-[#11161d]">
      <div
        className={`flex items-center justify-between border-b px-4 py-2 text-[11px] font-bold tracking-wider uppercase ${
          isCt
            ? "border-[#5b9bd5]/30 bg-[#5b9bd5]/10 text-sky-700 dark:text-[#7db6eb]"
            : "border-[#e0a243]/30 bg-[#e0a243]/10 text-amber-700 dark:text-[#e6b35c]"
        }`}
      >
        <span>{title}</span>
        <span className={outcome === "WIN" ? "text-emerald-700 dark:text-[#3fb950]" : outcome === "DRAW" ? "text-amber-700 dark:text-[#e0a243]" : "text-slate-500 dark:text-[#8b949e]"}>
          {outcome}
        </span>
      </div>

      <div className="overflow-x-auto">
        <table className="w-full text-left text-xs">
          <thead className="border-b border-slate-200 bg-slate-50 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:border-[#1e2631] dark:bg-[#0d1117] dark:text-[#8b949e]">
            <tr>
              <th className="px-4 py-2">Player</th>
              {headerBtn("kills", "K / D / A")}
              {headerBtn("kd", "KD")}
              {headerBtn("adr", "ADR")}
              {headerBtn("kast", "KAST")}
              {headerBtn("headshotPercent", "HS%")}
              <th className="px-2.5 py-2 text-right">FK:FD</th>
              <th className="px-2.5 py-2 text-right">TRD</th>
              {headerBtn("utilityDamage", "Util")}
              {headerBtn("flashAssists", "Flash")}
              {headerBtn("clutchWinrate", "Clutch")}
              {headerBtn("impactRating", "Impact")}
              <th className="px-4 py-2 text-right">Weapon</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100 dark:divide-[#1a2029]">
            {sorted.map((p) => {
              const display = resolvePlayerDisplayName(p.steamId64, p.personaName);
              const kd = p.deaths > 0 ? p.kills / p.deaths : p.kills;
              return (
                <tr
                  key={p.steamId64}
                  onClick={() => onPickPlayer(p.steamId64)}
                  className="cursor-pointer transition-colors hover:bg-slate-50 dark:hover:bg-[#171d26]"
                >
                  <td className="px-4 py-2">
                    <div className="flex items-center gap-2.5">
                      <PlayerAvatar
                        steamId64={p.steamId64}
                        personaName={p.personaName}
                        avatarUrl={p.avatarUrl}
                        size="sm"
                      />
                      <div className="min-w-0">
                        <div className="truncate font-semibold text-slate-900 dark:text-[#e6edf3]">
                          {display.name}
                        </div>
                      </div>
                    </div>
                  </td>
                  <td className="px-2.5 py-2 text-right font-semibold tabular-nums whitespace-nowrap">
                    <span>{p.kills}</span>
                    <span className="text-slate-400 dark:text-[#6e7681]"> / {p.deaths} / {p.assists}</span>
                  </td>
                  <td className={`px-2.5 py-2 text-right font-semibold tabular-nums ${valueTone(kd, 1.15, 0.85)}`}>
                    {kd.toFixed(2)}
                  </td>
                  <td className="px-2.5 py-2 text-right font-bold tabular-nums">
                    <div className="inline-flex flex-col items-end gap-0.5">
                      <span className={valueTone(p.adr, 85, 68)}>{p.adr.toFixed(1)}</span>
                      <div className="h-1 w-12 overflow-hidden rounded-full bg-slate-200 dark:bg-[#1f2630]">
                        <div
                          className={`h-full ${barFill(p.adr, 85, 68)}`}
                          style={{ width: `${Math.max(8, Math.min(100, (p.adr / 130) * 100))}%` }}
                        />
                      </div>
                    </div>
                  </td>
                  <td className={`px-2.5 py-2 text-right tabular-nums ${valueTone(p.kast, 74, 64)}`}>
                    {p.kast.toFixed(0)}%
                  </td>
                  <td className="px-2.5 py-2 text-right tabular-nums text-slate-700 dark:text-[#c9d1d9]">
                    {p.headshotPercent.toFixed(0)}%
                  </td>
                  <td className="px-2.5 py-2 text-right tabular-nums text-slate-600 dark:text-[#c9d1d9]">
                    {p.firstKills ?? 0}:{p.firstDeaths ?? 0}
                  </td>
                  <td className="px-2.5 py-2 text-right tabular-nums text-slate-600 dark:text-[#8b949e]">
                    {p.tradeKills ?? 0}
                  </td>
                  <td className="px-2.5 py-2 text-right tabular-nums text-slate-600 dark:text-[#8b949e]">
                    {p.utilityDamage.toFixed(1)}
                  </td>
                  <td className="px-2.5 py-2 text-right tabular-nums text-slate-600 dark:text-[#8b949e]">
                    {p.flashAssists.toFixed(2)}
                  </td>
                  <td className="px-2.5 py-2 text-right tabular-nums text-slate-600 dark:text-[#8b949e]">
                    {p.clutchWinrate.toFixed(0)}%
                  </td>
                  <td className={`px-2.5 py-2 text-right font-bold tabular-nums ${valueTone(p.impactRating, 1.15, 0.9)}`}>
                    {p.impactRating.toFixed(2)}
                  </td>
                  <td className="px-4 py-2 text-right text-[11px] font-medium text-slate-500 dark:text-[#8b949e]">
                    {p.dominantWeaponCategory}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
}

export function MatchesPage() {
  const { accessToken, user } = useAuth();

  const [matchesPage, setMatchesPage] = useState<PagedResult<MatchSummary>>({
    items: [],
    totalCount: 0,
    page: 1,
    pageSize: 9,
    totalPages: 0
  });
  const [selectedMatch, setSelectedMatch] = useState<MatchDetail | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showUploadPanel, setShowUploadPanel] = useState(false);
  const [activeTab, setActiveTab] = useState<"matches" | "heatmap">("matches");
  const [sbSortKey, setSbSortKey] = useState<ScoreboardSortKey>("impactRating");
  const [sbSortDir, setSbSortDir] = useState<"asc" | "desc">("desc");
  const [showAllChips, setShowAllChips] = useState(false);

  const [search, setSearch] = useState("");
  const [mapFilter, setMapFilter] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [fromUtc, setFromUtc] = useState("");
  const [toUtc, setToUtc] = useState("");
  const [sortBy, setSortBy] = useState("playedAt");
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">("desc");
  const [page, setPage] = useState(1);

  const [uploadSteamId, setUploadSteamId] = useState("76561198000000001");
  const [uploadFile, setUploadFile] = useState<File | null>(null);
  const [uploadPlayedAt, setUploadPlayedAt] = useState("");
  const [uploadValidationError, setUploadValidationError] = useState<string | null>(null);

  const [lookupSteamId, setLookupSteamId] = useState("76561198303885566");
  const [career, setCareer] = useState<PlayerCareer | null>(null);
  const [playerHistory, setPlayerHistory] = useState<PagedResult<PlayerMatchHistoryItem> | null>(
    null
  );
  const [teamSynergy, setTeamSynergy] = useState<{ a: number; b: number } | null>(null);
  const [pollingBaseline, setPollingBaseline] = useState<number | null>(null);

  const loadMatches = useCallback(async () => {
    const data = await fetchMatches({
      search: search || undefined,
      mapName: mapFilter || undefined,
      replayStatus: statusFilter || undefined,
      fromUtc: fromUtc ? new Date(fromUtc).toISOString() : undefined,
      toUtc: toUtc ? new Date(toUtc).toISOString() : undefined,
      sortBy,
      sortDirection,
      page,
      pageSize: 9
    });
    setMatchesPage(data);
  }, [search, mapFilter, statusFilter, fromUtc, toUtc, sortBy, sortDirection, page]);

  const loadAction = useAsyncAction(loadMatches);
  const detailAction = useAsyncAction(async (id: string) => {
    const detail = await fetchMatchDetail(id);
    setSelectedMatch(detail);
  });
  const deleteAction = useAsyncAction(async (id: string) => {
    await deleteMatch(id, accessToken);
    if (selectedMatch?.id === id) setSelectedMatch(null);
    setNotice("Match deleted.");
    await loadMatches();
  });
  const seedAction = useAsyncAction(async () => {
    const res = await seedMatches(35);
    setNotice(`Seeded ${res.insertedMatches} sample CS2 matches.`);
    await loadMatches();
  });
  const syncAction = useAsyncAction(async () => {
    const res = await triggerSteamSync(accessToken, user?.id);
    setNotice(res.message);
  });
  const uploadAction = useAsyncAction(async () => {
    if (!uploadFile) return;
    const playedIso = uploadPlayedAt
      ? new Date(uploadPlayedAt).toISOString()
      : uploadFile.lastModified
        ? new Date(uploadFile.lastModified).toISOString()
        : undefined;
    const res = await uploadDemoFile(uploadSteamId, uploadFile, accessToken, user?.id, playedIso);
    setNotice(`${res.message} Auto-refreshing when parsing completes...`);
    setPollingBaseline(matchesPage.totalCount);
    setUploadFile(null);
    setUploadPlayedAt("");
  });
  const playerAction = useAsyncAction(async (sid: string) => {
    const [careerData, histData] = await Promise.all([
      fetchPlayerCareer(sid),
      fetchPlayerMatches(sid, { page: 1, pageSize: 30, sortBy: "playedAt", sortDirection: "desc" })
    ]);
    setCareer(careerData);
    setPlayerHistory(histData);
  });
  const recomputeFcmAction = useAsyncAction(async (sid: string) => {
    const updated = await recomputePlayerFcm(sid);
    setCareer(updated);
    setNotice(`FCM role profile updated for ${updated.personaName ?? sid}.`);
  });

  useEffect(() => {
    const timer = window.setTimeout(() => {
      void loadAction.execute();
    }, 180);
    return () => window.clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [page, sortBy, sortDirection, mapFilter, statusFilter, fromUtc, toUtc, search]);

  // Automatycznie otwórz pierwszy mecz i profil gracza (zalogowanego albo lidera meczu) — zero zbędnego klikania
  useEffect(() => {
    if (matchesPage.items.length === 0) return;
    if (!selectedMatch && !detailAction.isPending) {
      void detailAction.execute(matchesPage.items[0].id);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [matchesPage.items]);

  useEffect(() => {
    if (career || playerAction.isPending) return;
    const preferredSid = user?.steamId64 ?? selectedMatch?.players?.[0]?.steamId64;
    if (preferredSid) {
      setLookupSteamId(preferredSid);
      void playerAction.execute(preferredSid);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [selectedMatch, user?.steamId64]);

  // Real ANFIS Team Synergy comparison for the 5v5 rosters of the open match
  useEffect(() => {
    if (!selectedMatch || selectedMatch.players.length < 4) {
      setTeamSynergy(null);
      return;
    }
    const teamA = selectedMatch.players.filter((p) => p.teamSide.toUpperCase() === "CT");
    const teamB = selectedMatch.players.filter((p) => p.teamSide.toUpperCase() !== "CT");
    const squadA = teamA.length >= 2 ? teamA : selectedMatch.players.slice(0, 5);
    const squadB = teamB.length >= 2 ? teamB : selectedMatch.players.slice(5);
    if (squadA.length === 0 || squadB.length === 0) return;

    const toFeatures = (squad: MatchPlayerStat[]) => {
      const adrs = squad.map((p) => p.adr);
      const adrAvg = adrs.reduce((s, v) => s + v, 0) / adrs.length;
      const adrStd = Math.sqrt(adrs.reduce((s, v) => s + (v - adrAvg) ** 2, 0) / adrs.length);
      const kastAvg = Math.min(100, Math.max(0, squad.reduce((s, v) => s + v.kast, 0) / squad.length));
      const totalRounds = Math.max(selectedMatch.scoreTeamA + selectedMatch.scoreTeamB, 1);
      const assistsPerRound = Math.min(5, Math.max(0, squad.reduce((s, p) => s + p.assists, 0) / (totalRounds * squad.length)));
      return { adrAvg, kastAvg, adrStd, assistsPerRound };
    };

    let active = true;
    Promise.all([
      predictResearchSynergy(toFeatures(squadA)),
      predictResearchSynergy(toFeatures(squadB))
    ])
      .then(([resA, resB]) => {
        if (!active) return;
        const sum = resA.predictedRoundWinShare + resB.predictedRoundWinShare;
        if (sum > 0) {
          setTeamSynergy({
            a: (resA.predictedRoundWinShare / sum) * 100,
            b: (resB.predictedRoundWinShare / sum) * 100
          });
        }
      })
      .catch(() => {
        if (active) setTeamSynergy(null);
      });

    return () => {
      active = false;
    };
  }, [selectedMatch]);

  // Auto-polling after manual .dem upload until parsed match arrives
  useEffect(() => {
    if (pollingBaseline === null) return;
    let attempts = 0;
    const timer = window.setInterval(async () => {
      attempts += 1;
      try {
        const res = await fetchMatches({ page: 1, pageSize: 9, sortBy: "playedAt", sortDirection: "desc" });
        if (res.totalCount > pollingBaseline) {
          setMatchesPage(res);
          setPollingBaseline(null);
          setNotice("Replay parsed! Match added and opened automatically.");
          if (res.items[0]) {
            void detailAction.execute(res.items[0].id);
          }
          window.clearInterval(timer);
        } else if (attempts >= 12) {
          setPollingBaseline(null);
          window.clearInterval(timer);
        }
      } catch {
        // ignore transient poll error
      }
    }, 4000);
    return () => window.clearInterval(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [pollingBaseline]);

  const pickPlayer = (sid: string) => {
    setLookupSteamId(sid);
    void playerAction.execute(sid);
  };

  const handleScoreboardSort = (key: ScoreboardSortKey) => {
    if (sbSortKey === key) {
      setSbSortDir((prev) => (prev === "desc" ? "asc" : "desc"));
    } else {
      setSbSortKey(key);
      setSbSortDir("desc");
    }
  };

  const handleFilterSubmit = (e: FormEvent) => {
    e.preventDefault();
    setPage(1);
    void loadAction.execute();
  };

  const handleUploadSubmit = (e: FormEvent) => {
    e.preventDefault();
    setUploadValidationError(null);
    const trimmed = uploadSteamId.trim();
    if (!/^7656119\d{10}$/.test(trimmed)) {
      setUploadValidationError("SteamID64 must have 17 digits starting with 7656119.");
      return;
    }
    if (!uploadFile) {
      setUploadValidationError("Please choose a .dem or .dem.bz2 replay file.");
      return;
    }
    const lower = uploadFile.name.toLowerCase();
    if (!lower.endsWith(".dem") && !lower.endsWith(".dem.bz2")) {
      setUploadValidationError("Only .dem and .dem.bz2 files are supported.");
      return;
    }
    if (uploadFile.size > 350 * 1024 * 1024) {
      setUploadValidationError("Maximum replay size is 350 MB.");
      return;
    }
    void uploadAction.execute();
  };

  const handlePlayerLookup = (e: FormEvent) => {
    e.preventDefault();
    if (!lookupSteamId.trim()) return;
    void playerAction.execute(lookupSteamId.trim());
  };

  const memberships = useMemo(
    () => parseMemberships(career?.fcmMembershipJson ?? null),
    [career?.fcmMembershipJson]
  );

  const ctPlayers = useMemo(
    () => selectedMatch?.players.filter((p) => p.teamSide.toUpperCase() === "CT") ?? [],
    [selectedMatch]
  );
  const tPlayers = useMemo(
    () => selectedMatch?.players.filter((p) => p.teamSide.toUpperCase() !== "CT") ?? [],
    [selectedMatch]
  );

  const careerDisplay = career
    ? resolvePlayerDisplayName(career.steamId64, career.personaName)
    : null;

  const isBusy =
    loadAction.isPending ||
    detailAction.isPending ||
    seedAction.isPending ||
    syncAction.isPending ||
    uploadAction.isPending ||
    recomputeFcmAction.isPending;

  return (
    <div className="space-y-5">
      <LoadingOverlay
        visible={uploadAction.isPending || syncAction.isPending}
        message="Queueing replay ingest job..."
      />

      {/* Prosty nagłówek sekcji bez neonów */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 pb-4 dark:border-[#1e2631]">
        <div className="flex flex-wrap items-center gap-4">
          <div>
            <h1 className="text-xl font-bold tracking-tight text-slate-900 dark:text-white">
              Matches
            </h1>
            <p className="text-xs text-slate-500 dark:text-[#8b949e]">
              {matchesPage.totalCount} records &middot; CT/T scoreboards, analytics &amp; 2D kill heatmap
            </p>
          </div>
          <div className="inline-flex rounded-md border border-slate-200 bg-slate-50 p-0.5 dark:border-[#2a3340] dark:bg-[#0d1117]">
            {(
              [
                ["matches", "Matches"],
                ["heatmap", "2D Heatmap"]
              ] as const
            ).map(([key, label]) => (
              <button
                key={key}
                type="button"
                onClick={() => setActiveTab(key)}
                className={`rounded px-3 py-1 text-xs font-semibold transition ${
                  activeTab === key
                    ? "bg-[#e0a243] text-[#0b0e13]"
                    : "text-slate-600 hover:text-slate-900 dark:text-[#8b949e] dark:hover:text-white"
                }`}
              >
                {label}
              </button>
            ))}
          </div>
        </div>

        <div className="flex flex-wrap gap-2">
          <ActionButton
            variant="secondary"
            onClick={() => setShowUploadPanel((open) => !open)}
            className="rounded-md py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#161b22] dark:hover:bg-[#1f2630]"
          >
            <Upload className="h-3.5 w-3.5" />
            Upload .dem
          </ActionButton>
          <ActionButton
            variant="secondary"
            isPending={seedAction.isPending}
            onClick={() => void seedAction.execute()}
            className="rounded-md py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#161b22] dark:hover:bg-[#1f2630]"
          >
            <Database className="h-3.5 w-3.5" />
            Seed 35
          </ActionButton>
          <ActionButton
            variant="amber"
            isPending={syncAction.isPending}
            onClick={() => void syncAction.execute()}
            className="rounded-md py-1.5 text-xs"
          >
            <RefreshCw className="h-3.5 w-3.5" />
            Sync Steam
          </ActionButton>
        </div>
      </div>

      {notice && (
        <div className="flex items-center justify-between rounded-md border border-[#3fb950]/40 bg-[#3fb950]/10 px-3.5 py-2 text-xs font-medium text-emerald-700 dark:text-[#3fb950]">
          <span>{notice}</span>
          <button type="button" onClick={() => setNotice(null)} aria-label="Dismiss notice">
            <X className="h-3.5 w-3.5" />
          </button>
        </div>
      )}

      {(loadAction.errorMessage ||
        syncAction.errorMessage ||
        uploadAction.errorMessage ||
        playerAction.errorMessage ||
        recomputeFcmAction.errorMessage ||
        uploadValidationError) && (
        <div className="rounded-md border border-[#f85149]/40 bg-[#f85149]/10 px-3.5 py-2 text-xs font-medium text-rose-700 dark:text-[#f85149]">
          {uploadValidationError ??
            uploadAction.errorMessage ??
            syncAction.errorMessage ??
            recomputeFcmAction.errorMessage ??
            playerAction.errorMessage ??
            loadAction.errorMessage}
        </div>
      )}

      {showUploadPanel && (
        <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
          <div className="mb-3 text-xs font-bold tracking-wider text-slate-600 uppercase dark:text-[#c9d1d9]">
            Upload replay (.dem / .dem.bz2)
          </div>
          <AppForm onSubmit={handleUploadSubmit} className="grid gap-3 md:grid-cols-12 md:items-end">
            <label className="md:col-span-3">
              <span className="mb-1 block text-[11px] font-medium text-slate-500 dark:text-[#8b949e]">
                SteamID64
              </span>
              <input
                type="text"
                value={uploadSteamId}
                onChange={(e) => setUploadSteamId(e.target.value)}
                className="w-full rounded-md border border-slate-300 bg-white px-3 py-1.5 font-mono text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
              />
            </label>
            <label className="md:col-span-4">
              <span className="mb-1 block text-[11px] font-medium text-slate-500 dark:text-[#8b949e]">
                Demo file (max 350 MB)
              </span>
              <input
                type="file"
                accept=".dem,.bz2"
                onChange={(e) => {
                  const chosen = e.target.files?.[0] ?? null;
                  setUploadFile(chosen);
                  if (chosen && chosen.lastModified) {
                    const local = new Date(chosen.lastModified);
                    const offsetMs = local.getTimezoneOffset() * 60000;
                    setUploadPlayedAt(new Date(local.getTime() - offsetMs).toISOString().slice(0, 16));
                  }
                }}
                className="w-full rounded-md border border-slate-300 bg-white px-2.5 py-1 text-xs file:mr-3 file:rounded file:border-0 file:bg-slate-200 file:px-2.5 file:py-1 file:text-[11px] file:font-semibold dark:border-[#2a3340] dark:bg-[#0d1117] dark:file:bg-[#1f2630] dark:file:text-[#e6edf3]"
              />
            </label>
            <label className="md:col-span-3">
              <span className="mb-1 block text-[11px] font-medium text-slate-500 dark:text-[#8b949e]">
                Match date (auto from file)
              </span>
              <input
                type="datetime-local"
                value={uploadPlayedAt}
                onChange={(e) => setUploadPlayedAt(e.target.value)}
                className="w-full rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
              />
            </label>
            <div className="md:col-span-2">
              <ActionButton type="submit" variant="amber" isPending={uploadAction.isPending} className="w-full rounded-md py-1.5 text-xs">
                Queue Parse
              </ActionButton>
            </div>
          </AppForm>
        </section>
      )}

      {activeTab === "heatmap" ? (
        <KillHeatmap />
      ) : (
        <>

      {/* Wybrany mecz: baner ze zdjęciem mapy + split scoreboard */}
      {selectedMatch && (
        <section className="overflow-hidden rounded-lg border border-slate-200 bg-white dark:border-[#1e2631] dark:bg-[#11161d]">
          {(() => {
            const ctOutcome = selectedMatch.scoreTeamA > selectedMatch.scoreTeamB ? "WIN" : selectedMatch.scoreTeamA < selectedMatch.scoreTeamB ? "LOSS" : "DRAW";
            const tOutcome = selectedMatch.scoreTeamB > selectedMatch.scoreTeamA ? "WIN" : selectedMatch.scoreTeamB < selectedMatch.scoreTeamA ? "LOSS" : "DRAW";
            const st = statusDot(selectedMatch.replayStatus);
            return (
              <>
                <div className="relative h-44 overflow-hidden bg-[#0b0e13]">
                  <img
                    src={getMapImage(selectedMatch.mapName)}
                    alt={selectedMatch.mapName}
                    className="absolute inset-0 h-full w-full object-cover object-center"
                  />
                  <div className="absolute inset-0 bg-gradient-to-t from-[#0b0e13] via-[#0b0e13]/65 to-[#0b0e13]/30" />
                  <div className="absolute inset-0 bg-gradient-to-r from-[#0b0e13]/90 via-transparent to-[#0b0e13]/70" />

                  <div className="relative flex h-full flex-col justify-between p-5 text-white">
                    <div className="flex items-start justify-between">
                      <div className="flex items-center gap-2 text-xs text-white/75">
                        <span className={`h-2 w-2 rounded-full ${st.dot}`} />
                        <span className="font-semibold">{st.label}</span>
                        <span className="text-white/35">&middot;</span>
                        <span className="text-[11px] uppercase tracking-wider text-white/65">Premier</span>
                        {selectedMatch.scoreTeamA + selectedMatch.scoreTeamB < 10 && (
                          <span
                            title="Short match (under 10 rounds) — visible in history, excluded from EMA-5 & FCM role"
                            className="rounded border border-amber-400/40 bg-amber-500/20 px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wider text-amber-200"
                          >
                            &lt;10 rds · no EMA
                          </span>
                        )}
                      </div>
                      <button
                        type="button"
                        onClick={() => setSelectedMatch(null)}
                        className="inline-flex items-center gap-1 rounded-md border border-white/20 bg-black/45 px-2.5 py-1 text-xs font-medium text-white transition hover:bg-black/70"
                      >
                        <X className="h-3.5 w-3.5" />
                        Close
                      </button>
                    </div>

                    <div className="flex flex-wrap items-end justify-between gap-4">
                      <div>
                        <div className="text-[11px] font-semibold tracking-wider text-white/65 uppercase">
                          {formatDate(selectedMatch.playedAtUtc)}
                        </div>
                        <h2 className="text-3xl font-extrabold tracking-tight">
                          {getMapLabel(selectedMatch.mapName)}
                        </h2>
                      </div>
                      <div className="flex items-baseline gap-3 font-black tabular-nums">
                        <span className="text-4xl text-[#7db6eb]">{selectedMatch.scoreTeamA}</span>
                        <span className="text-lg font-normal text-white/40">:</span>
                        <span className="text-4xl text-[#e6b35c]">{selectedMatch.scoreTeamB}</span>
                      </div>
                    </div>
                  </div>
                </div>

                <div className="space-y-3 p-4">
                  {teamSynergy && (
                    <div className="rounded-md border border-slate-200 bg-slate-50 px-3.5 py-2.5 dark:border-[#1e2631] dark:bg-[#0d1117]">
                      <div className="mb-1.5 flex items-center justify-between text-[10px] font-semibold uppercase tracking-wider text-slate-500 dark:text-[#8b949e]">
                        <span className="text-sky-700 dark:text-[#7db6eb]">Team A · {teamSynergy.a.toFixed(1)}%</span>
                        <span>ANFIS Expected Win Share</span>
                        <span className="text-amber-700 dark:text-[#e6b35c]">{teamSynergy.b.toFixed(1)}% · Team B</span>
                      </div>
                      <div className="flex h-2 w-full overflow-hidden rounded-full bg-slate-200 dark:bg-[#1e2631]">
                        <div className="h-full bg-[#5b9bd5]" style={{ width: `${teamSynergy.a}%` }} />
                        <div className="h-full bg-[#e0a243]" style={{ width: `${teamSynergy.b}%` }} />
                      </div>
                    </div>
                  )}
                  <MatchHighlights players={selectedMatch.players} onPickPlayer={pickPlayer} />
                  <TeamScoreboard
                    title="Team A (Started CT)"
                    side="CT"
                    players={ctPlayers.length > 0 ? ctPlayers : selectedMatch.players.slice(0, 5)}
                    outcome={ctOutcome}
                    sortKey={sbSortKey}
                    sortDir={sbSortDir}
                    onSortChange={handleScoreboardSort}
                    onPickPlayer={pickPlayer}
                  />
                  <TeamScoreboard
                    title="Team B (Started T)"
                    side="T"
                    players={tPlayers.length > 0 ? tPlayers : selectedMatch.players.slice(5)}
                    outcome={tOutcome}
                    sortKey={sbSortKey}
                    sortDir={sbSortDir}
                    onSortChange={handleScoreboardSort}
                    onPickPlayer={pickPlayer}
                  />
                </div>
              </>
            );
          })()}
        </section>
      )}

      {/* Profil gracza + radar FCM */}
      <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <h2 className="text-xs font-bold tracking-wider text-slate-600 uppercase dark:text-[#c9d1d9]">
            Player Profile &amp; FCM Role Radar
          </h2>
          <AppForm onSubmit={handlePlayerLookup} className="flex flex-wrap gap-2">
            <input
              type="text"
              value={lookupSteamId}
              onChange={(e) => setLookupSteamId(e.target.value)}
              placeholder="7656119..."
              className="w-48 rounded-md border border-slate-300 bg-white px-2.5 py-1.5 font-mono text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
            />
            <ActionButton
              type="submit"
              variant="secondary"
              isPending={playerAction.isPending}
              className="rounded-md py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#161b22]"
            >
              Load
            </ActionButton>
            <ActionButton
              type="button"
              variant="amber"
              disabled={!career}
              isPending={recomputeFcmAction.isPending}
              onClick={() => career && void recomputeFcmAction.execute(career.steamId64)}
              className="rounded-md py-1.5 text-xs"
            >
              Recompute FCM
            </ActionButton>
          </AppForm>
        </div>

        {career && careerDisplay ? (
          <div className="space-y-5">
            <div className="grid gap-5 lg:grid-cols-12">
              <div className="space-y-4 lg:col-span-7">
              <div className="flex items-center gap-3.5 border-b border-slate-200 pb-4 dark:border-[#1e2631]">
                <PlayerAvatar
                  steamId64={career.steamId64}
                  personaName={career.personaName}
                  avatarUrl={career.avatarUrl}
                  size="lg"
                />
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <h3 className="truncate text-xl font-bold text-slate-900 dark:text-white">
                      {careerDisplay.name}
                    </h3>
                    <a
                      href={`https://steamcommunity.com/profiles/${career.steamId64}`}
                      target="_blank"
                      rel="noreferrer"
                      title="Open Steam profile"
                      className="rounded border border-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-500 transition hover:border-[#e0a243]/60 hover:text-[#e0a243] dark:border-[#2a3340] dark:text-[#8b949e]"
                    >
                      Steam ↗
                    </a>
                  </div>
                  <div className="text-[11px] text-slate-500 dark:text-[#8b949e]">
                    {career.matchesCount} matches tracked
                  </div>
                  <div className="mt-1.5 flex flex-wrap gap-3 text-xs font-semibold">
                    <span className="text-[#e0a243]">
                      {career.dominantTacticalRole ?? "Unclassified"}
                    </span>
                    <span className="text-slate-300 dark:text-[#30363d]">|</span>
                    <span className="text-[#7db6eb]">
                      {career.dominantWeaponRole ?? "Rifler"}
                    </span>
                  </div>
                </div>
              </div>

              <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3">
                {[
                  { label: "ADR (EMA-5)", val: career.ema5Adr, max: 130, good: 85, mid: 68, text: career.ema5Adr.toFixed(1) },
                  { label: "KAST", val: career.ema5Kast, max: 100, good: 74, mid: 64, text: `${career.ema5Kast.toFixed(1)}%` },
                  { label: "Entry Win", val: career.ema5EntrySuccess, max: 100, good: 55, mid: 42, text: `${career.ema5EntrySuccess.toFixed(1)}%` },
                  { label: "HS%", val: career.ema5HeadshotPercent, max: 85, good: 48, mid: 35, text: `${career.ema5HeadshotPercent.toFixed(1)}%` },
                  { label: "Util DMG", val: career.ema5UtilityDamage, max: 15, good: 6, mid: 3, text: career.ema5UtilityDamage.toFixed(1) },
                  { label: "Clutch%", val: career.ema5ClutchWinrate, max: 100, good: 30, mid: 12, text: `${career.ema5ClutchWinrate.toFixed(1)}%` }
                ].map((kpi) => {
                  const stroke = kpi.val >= kpi.good ? "#3fb950" : kpi.val >= kpi.mid ? "#e0a243" : "#f85149";
                  return (
                    <div
                      key={kpi.label}
                      className="flex items-center justify-between gap-2 rounded-md border border-slate-200 bg-slate-50 px-3 py-2.5 dark:border-[#1e2631] dark:bg-[#0d1117]"
                    >
                      <div>
                        <div className="text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
                          {kpi.label}
                        </div>
                        <div className="mt-0.5 text-xl font-black tabular-nums text-slate-900 dark:text-white">
                          {kpi.text}
                        </div>
                      </div>
                      <KpiRing value={kpi.val} max={kpi.max} color={stroke} />
                    </div>
                  );
                })}
              </div>

              {playerHistory && playerHistory.items.length > 0 && (
                <div className="flex flex-wrap items-center gap-1.5">
                  {(showAllChips ? playerHistory.items : playerHistory.items.slice(0, 8)).map((item) => {
                    const isShort = item.scoreTeamA + item.scoreTeamB < 10;
                    return (
                    <div
                      key={item.matchRecordId}
                      title={isShort ? "Short match (<10 rounds) — excluded from EMA-5 & FCM role" : undefined}
                      className={`flex items-center gap-2 rounded-md border px-2.5 py-1 text-[11px] ${
                        isShort
                          ? "border-amber-300/60 bg-amber-50/60 dark:border-amber-500/30 dark:bg-amber-500/10"
                          : "border-slate-200 bg-slate-50 dark:border-[#1e2631] dark:bg-[#0d1117]"
                      }`}
                    >
                      <span
                        className={`h-1.5 w-1.5 rounded-full ${
                          item.wonMatch ? "bg-[#3fb950]" : "bg-[#f85149]"
                        }`}
                      />
                      <span className="font-semibold text-slate-700 dark:text-[#e6edf3]">
                        {getMapLabel(item.mapName)}
                      </span>
                      <span className="font-mono text-slate-500 dark:text-[#8b949e]">
                        {item.scoreTeamA}:{item.scoreTeamB}
                      </span>
                      {isShort && (
                        <span className="rounded bg-amber-500/20 px-1 text-[9px] font-bold uppercase text-amber-700 dark:text-[#e6b35c]">
                          &lt;10r
                        </span>
                      )}
                    </div>
                    );
                  })}
                  {playerHistory.items.length > 8 && (
                    <button
                      type="button"
                      onClick={() => setShowAllChips((v) => !v)}
                      className="rounded-md border border-slate-200 px-2.5 py-1 text-[11px] font-semibold text-amber-700 transition hover:bg-slate-100 dark:border-[#2a3340] dark:text-[#e0a243] dark:hover:bg-[#1f2630]"
                    >
                      {showAllChips ? "Show less" : `+${playerHistory.items.length - 8} more`}
                    </button>
                  )}
                </div>
              )}
            </div>

            <div className="flex flex-col justify-center rounded-md border border-slate-200 bg-slate-50 p-3 lg:col-span-5 dark:border-[#1e2631] dark:bg-[#0d1117]">
              <div className="mb-1 text-center text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
                Fuzzy Role Memberships
              </div>
              <FcmRadarChart memberships={memberships} />
            </div>
            </div>

            {playerHistory && playerHistory.items.length > 0 && (
              <PlayerAnalyticsPanel history={playerHistory.items} />
            )}
          </div>
        ) : (
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-md border border-dashed border-slate-300 px-4 py-5 text-xs text-slate-500 dark:border-[#2a3340] dark:text-[#8b949e]">
            <span>Select a player from a scoreboard or click Load to inspect their profile and FCM radar.</span>
            <ActionButton
              variant="secondary"
              onClick={() => void playerAction.execute(lookupSteamId)}
              className="rounded-md py-1 text-xs dark:border-[#2a3340] dark:bg-[#161b22]"
            >
              Load {lookupSteamId.slice(-6)}
            </ActionButton>
          </div>
        )}
      </section>

      {/* Filtry */}
      <AppForm
        onSubmit={handleFilterSubmit}
        className="grid gap-2 rounded-lg border border-slate-200 bg-white p-3 sm:grid-cols-2 lg:grid-cols-7 dark:border-[#1e2631] dark:bg-[#11161d]"
      >
        <div className="relative lg:col-span-2">
          <Search className="pointer-events-none absolute top-2 left-2.5 h-3.5 w-3.5 text-slate-400" />
          <input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Search map or Match ID..."
            className="w-full rounded-md border border-slate-300 bg-white py-1.5 pr-3 pl-8 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
          />
        </div>
        <select
          value={mapFilter}
          onChange={(e) => setMapFilter(e.target.value)}
          className="rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
        >
          <option value="">All maps</option>
          {MAPS.map((m) => (
            <option key={m} value={m}>
              {getMapLabel(m)}
            </option>
          ))}
        </select>
        <select
          value={statusFilter}
          onChange={(e) => setStatusFilter(e.target.value)}
          className="rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
        >
          <option value="">All statuses</option>
          <option value="2">Parsed</option>
          <option value="1">Pending</option>
          <option value="3">Expired</option>
          <option value="4">Failed</option>
        </select>
        <input
          type="date"
          value={fromUtc}
          onChange={(e) => setFromUtc(e.target.value)}
          className="rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
        />
        <input
          type="date"
          value={toUtc}
          onChange={(e) => setToUtc(e.target.value)}
          className="rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
        />
        <div className="flex gap-1.5">
          <ActionButton type="submit" isPending={loadAction.isPending} className="flex-1 rounded-md py-1.5 text-xs">
            Filter
          </ActionButton>
          <select
            value={`${sortBy}:${sortDirection}`}
            onChange={(e) => {
              const [sb, sd] = e.target.value.split(":");
              setSortBy(sb);
              setSortDirection((sd as "asc" | "desc") ?? "desc");
            }}
            aria-label="Sort matches"
            className="rounded-md border border-slate-300 bg-white px-2 py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
          >
            <option value="playedAt:desc">Newest</option>
            <option value="playedAt:asc">Oldest</option>
            <option value="mapName:asc">Map A-Z</option>
            <option value="scoreA:desc">Score ↓</option>
          </select>
        </div>
      </AppForm>

      {/* Karty meczów ze zdjęciem mapy w tle */}
      {matchesPage.items.length === 0 ? (
        <div className="rounded-lg border border-dashed border-slate-300 py-14 text-center text-xs text-slate-500 dark:border-[#2a3340] dark:text-[#8b949e]">
          {isBusy ? "Loading matches..." : "No matches found. Seed sample matches or upload a .dem file."}
        </div>
      ) : (
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
          {matchesPage.items.map((match) => {
            const isSelected = selectedMatch?.id === match.id;
            const st = statusDot(match.replayStatus);
            return (
              <article
                key={match.id}
                onClick={() => void detailAction.execute(match.id)}
                className={`group relative h-40 cursor-pointer overflow-hidden rounded-lg border bg-[#0b0e13] text-white transition-colors ${
                  isSelected
                    ? "border-[#e0a243] ring-1 ring-[#e0a243]"
                    : "border-white/10 hover:border-white/30"
                }`}
              >
                <img
                  src={getMapImage(match.mapName)}
                  alt={match.mapName}
                  loading="lazy"
                  className="absolute inset-0 h-full w-full object-cover object-center transition-transform duration-300 group-hover:scale-105"
                />
                <div className="absolute inset-0 bg-gradient-to-r from-[#0b0e13]/92 via-[#0b0e13]/70 to-[#0b0e13]/30" />
                <div className="absolute inset-0 bg-gradient-to-t from-[#0b0e13]/85 via-transparent to-black/25" />

                <div className="relative flex h-full flex-col justify-between p-4">
                  <div className="flex items-start justify-between gap-2">
                    <div>
                      <div className="text-lg font-extrabold tracking-tight leading-none">
                        {getMapLabel(match.mapName)}
                      </div>
                      <div className="mt-1 flex items-center gap-1.5 text-[10px] font-medium uppercase tracking-wider text-white/60">
                        <span>Premier &middot; {match.playerCount} players</span>
                        {match.scoreTeamA + match.scoreTeamB < 10 && (
                          <span
                            title="Short match (under 10 rounds) — excluded from EMA-5 & FCM role"
                            className="rounded border border-amber-400/40 bg-amber-500/20 px-1 py-0.5 text-[9px] font-semibold text-amber-200"
                          >
                            &lt;10r
                          </span>
                        )}
                      </div>
                    </div>
                    <div className="flex items-center gap-1.5 text-[10px] font-semibold text-white/85">
                      <span className={`h-1.5 w-1.5 rounded-full ${st.dot}`} />
                      <span>{st.label}</span>
                    </div>
                  </div>

                  <div className="flex items-end justify-between">
                    <div className="flex items-baseline gap-2 font-black tabular-nums">
                      <span className="text-3xl text-[#7db6eb]">{match.scoreTeamA}</span>
                      <span className="text-sm font-normal text-white/40">:</span>
                      <span className="text-3xl text-[#e6b35c]">{match.scoreTeamB}</span>
                    </div>

                    <div className="flex items-center gap-2 text-[11px] text-white/75">
                      <span>{formatDate(match.playedAtUtc)}</span>
                      <button
                        type="button"
                        aria-label="Delete match"
                        onClick={(e) => {
                          e.stopPropagation();
                          if (window.confirm(`Delete match on ${getMapLabel(match.mapName)}?`)) {
                            void deleteAction.execute(match.id);
                          }
                        }}
                        className="rounded p-1 text-white/50 transition hover:bg-black/60 hover:text-[#f85149]"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    </div>
                  </div>
                </div>
              </article>
            );
          })}
        </div>
      )}

      {/* Paginacja */}
      <div className="flex items-center justify-between text-xs text-slate-500 dark:text-[#8b949e]">
        <span>
          Page <strong className="text-slate-900 dark:text-white">{matchesPage.page}</strong> of{" "}
          {Math.max(matchesPage.totalPages, 1)} &middot; {matchesPage.totalCount} total
        </span>
        <div className="flex gap-1.5">
          <ActionButton
            variant="secondary"
            disabled={page <= 1 || loadAction.isPending}
            onClick={() => setPage((p) => Math.max(1, p - 1))}
            className="rounded-md py-1 text-xs dark:border-[#2a3340] dark:bg-[#161b22]"
          >
            <ChevronLeft className="h-3.5 w-3.5" />
            Prev
          </ActionButton>
          <ActionButton
            variant="secondary"
            disabled={page >= matchesPage.totalPages || loadAction.isPending}
            onClick={() => setPage((p) => p + 1)}
            className="rounded-md py-1 text-xs dark:border-[#2a3340] dark:bg-[#161b22]"
          >
            Next
            <ChevronRight className="h-3.5 w-3.5" />
          </ActionButton>
        </div>
      </div>
        </>
      )}
    </div>
  );
}
