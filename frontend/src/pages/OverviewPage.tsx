import { ArrowRight, FlaskConical, Radar, Swords, User } from "lucide-react";
import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { PlayerAvatar } from "../components/ui/PlayerAvatar";
import { useAuth } from "../context/AuthContext";
import {
  fetchMatches,
  fetchPlayerCareer,
  fetchResearchSummary,
  fetchSampleDemos
} from "../services/matchesApi";
import type { MatchSummary, PlayerCareer, ResearchSummaryResponse } from "../types/matches";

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

function labelMap(name: string): string {
  const clean = name.toLowerCase();
  if (clean === "de_dust2") return "Dust II";
  const base = clean.replace(/^de_/, "");
  return base.charAt(0).toUpperCase() + base.slice(1);
}

export function OverviewPage() {
  const { user } = useAuth();
  const [recentMatches, setRecentMatches] = useState<MatchSummary[]>([]);
  const [totalMatches, setTotalMatches] = useState<number>(0);
  const [demoCount, setDemoCount] = useState<number>(0);
  const [career, setCareer] = useState<PlayerCareer | null>(null);
  const [summary, setSummary] = useState<ResearchSummaryResponse | null>(null);

  useEffect(() => {
    fetchMatches({ page: 1, pageSize: 6, sortBy: "playedAt", sortDirection: "desc" })
      .then((res) => {
        setRecentMatches(res.items);
        setTotalMatches(res.totalCount);
      })
      .catch(() => {});

    fetchSampleDemos()
      .then((res) => setDemoCount(res.demos.length))
      .catch(() => {});

    fetchResearchSummary()
      .then((res) => setSummary(res))
      .catch(() => {});
  }, []);

  useEffect(() => {
    if (user?.steamId64) {
      fetchPlayerCareer(user.steamId64)
        .then((c) => setCareer(c))
        .catch(() => {});
    }
  }, [user?.steamId64]);

  const bestAnfisRow = summary?.anfisVsMlpSummary.find((r) => r.model === "ANFIS" && r.dataset === "archive2");

  return (
    <div className="space-y-5">
      {/* Hero strip */}
      <section className="relative overflow-hidden rounded-lg border border-slate-200 bg-[#0b0e13] text-white dark:border-[#1e2631]">
        <img
          src="/maps/de_mirage.jpg"
          alt="CS2 Mirage"
          className="absolute inset-0 h-full w-full object-cover object-center opacity-35"
        />
        <div className="absolute inset-0 bg-gradient-to-r from-[#0b0e13] via-[#0b0e13]/85 to-[#0b0e13]/40" />

        <div className="relative flex flex-wrap items-center justify-between gap-4 p-6">
          <div className="max-w-xl">
            <div className="text-[10px] font-bold tracking-[0.18em] text-[#e0a243] uppercase">
              Counter-Strike 2 Analytics Platform
            </div>
            <h1 className="mt-1 text-3xl font-extrabold tracking-tight">
              {user?.personaName ? `Welcome back, ${user.personaName}` : "SniperKOZA Match Hub"}
            </h1>
            <p className="mt-1.5 text-sm text-white/70">
              Real CS2 replay parsing, 2D tactical radars, round-by-round mini-replays, fuzzy role clustering, and ANFIS squad synergy inference.
            </p>
            <div className="mt-4 flex flex-wrap gap-2">
              <Link
                to="/matches"
                className="inline-flex items-center gap-1.5 rounded-md bg-[#e0a243] px-4 py-2 text-xs font-bold text-[#0b0e13] transition hover:bg-[#e9b35d]"
              >
                <Swords className="h-3.5 w-3.5" />
                Open Matches
              </Link>
              <Link
                to="/research"
                className="inline-flex items-center gap-1.5 rounded-md border border-white/20 bg-black/40 px-4 py-2 text-xs font-semibold text-white transition hover:bg-black/65"
              >
                <FlaskConical className="h-3.5 w-3.5" />
                Fuzzy AI Lab
              </Link>
              {!user && (
                <Link
                  to="/auth"
                  className="inline-flex items-center gap-1.5 rounded-md border border-[#66c0f4]/40 bg-[#171a21]/80 px-4 py-2 text-xs font-semibold text-[#c6e6fa] transition hover:bg-[#1f2630]"
                >
                  <User className="h-3.5 w-3.5" />
                  Sign in with Steam
                </Link>
              )}
            </div>
          </div>

          {career && (
            <div className="flex items-center gap-3.5 rounded-lg border border-white/15 bg-black/55 p-4 backdrop-blur-sm">
              <PlayerAvatar
                steamId64={career.steamId64}
                personaName={career.personaName ?? user?.personaName}
                avatarUrl={career.avatarUrl ?? user?.steamAvatarUrl}
                size="lg"
              />
              <div>
                <div className="text-xs font-bold text-[#e0a243]">
                  {career.dominantTacticalRole ?? "Unclassified"}
                </div>
                <div className="mt-1 flex gap-4 text-xs tabular-nums">
                  <div>
                    <div className="text-[10px] text-white/50">ADR</div>
                    <div className="font-bold">{career.ema5Adr.toFixed(1)}</div>
                  </div>
                  <div>
                    <div className="text-[10px] text-white/50">KAST</div>
                    <div className="font-bold">{career.ema5Kast.toFixed(0)}%</div>
                  </div>
                  <div>
                    <div className="text-[10px] text-white/50">HS%</div>
                    <div className="font-bold">{career.ema5HeadshotPercent.toFixed(0)}%</div>
                  </div>
                </div>
              </div>
            </div>
          )}
        </div>
      </section>

      {/* KPI Strip */}
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {[
          { label: "Tracked Matches", value: String(totalMatches), sub: "PostgreSQL matches" },
          { label: "Full 2D Replays", value: String(demoCount), sub: "Real .dem files ready" },
          {
            label: "ANFIS Synergy R²",
            value: bestAnfisRow && typeof bestAnfisRow.r2_mean === "number" ? bestAnfisRow.r2_mean.toFixed(3) : "0.793",
            sub: "5-fold GroupKFold"
          },
          { label: "FCM Archetypes", value: "8", sub: "Soft role memberships" }
        ].map((kpi) => (
          <div
            key={kpi.label}
            className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]"
          >
            <div className="text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
              {kpi.label}
            </div>
            <div className="mt-1 text-2xl font-bold tabular-nums text-slate-900 dark:text-white">
              {kpi.value}
            </div>
            <div className="text-[11px] text-slate-500 dark:text-[#6e7681]">{kpi.sub}</div>
          </div>
        ))}
      </div>

      {/* Recent matches */}
      <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
        <div className="mb-3 flex items-center justify-between">
          <h2 className="text-xs font-bold tracking-wider text-slate-700 uppercase dark:text-[#c9d1d9]">
            Recent Matches
          </h2>
          <Link
            to="/matches"
            className="inline-flex items-center gap-1 text-xs font-semibold text-amber-700 hover:underline dark:text-[#e0a243]"
          >
            View all <ArrowRight className="h-3.5 w-3.5" />
          </Link>
        </div>

        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
          {recentMatches.map((m) => (
            <Link
              key={m.id}
              to="/matches"
              className="group relative h-28 overflow-hidden rounded-md border border-white/10 bg-[#0b0e13] text-white transition hover:border-[#e0a243]/60"
            >
              <img
                src={MAP_IMAGE[m.mapName.toLowerCase()] ?? "/maps/de_mirage.jpg"}
                alt={m.mapName}
                className="absolute inset-0 h-full w-full object-cover object-center transition-transform duration-300 group-hover:scale-105"
              />
              <div className="absolute inset-0 bg-gradient-to-r from-[#0b0e13]/92 via-[#0b0e13]/70 to-[#0b0e13]/30" />
              <div className="relative flex h-full items-end justify-between p-3.5">
                <div>
                  <div className="text-base font-extrabold leading-none">{labelMap(m.mapName)}</div>
                  <div className="mt-1 text-[10px] text-white/65">
                    {m.playedAtUtc
                      ? new Date(m.playedAtUtc).toLocaleDateString("en-GB", {
                          day: "2-digit",
                          month: "short",
                          year: "numeric"
                        })
                      : "Premier"}
                  </div>
                </div>
                <div className="flex items-baseline gap-1.5 text-2xl font-black tabular-nums">
                  <span className="text-[#7db6eb]">{m.scoreTeamA}</span>
                  <span className="text-xs font-normal text-white/40">:</span>
                  <span className="text-[#e6b35c]">{m.scoreTeamB}</span>
                </div>
              </div>
            </Link>
          ))}
        </div>
      </section>

      {/* Feature cards */}
      <div className="grid gap-3 md:grid-cols-3">
        {[
          {
            to: "/matches",
            icon: Swords,
            title: "Scoreboards & Form Trends",
            desc: "Split CT/T tables with FK:FD, Trade kills, MVP highlights, map pool, and weapon share."
          },
          {
            to: "/matches",
            icon: Radar,
            title: "2D Radar & Round Replay",
            desc: "Heat density maps, utility pops, flashbang efficiency, economy tiers, and live 2D playback."
          },
          {
            to: "/research",
            icon: FlaskConical,
            title: "Fuzzy AI Lab",
            desc: "Interactive FCM clustering, 3D PCA orbit, ANFIS squad synergy predictor, and GroupKFold benchmarks."
          }
        ].map((card) => {
          const Icon = card.icon;
          return (
            <Link
              key={card.title}
              to={card.to}
              className="rounded-lg border border-slate-200 bg-white p-4 transition hover:border-amber-500/50 dark:border-[#1e2631] dark:bg-[#11161d] dark:hover:border-[#e0a243]/50"
            >
              <Icon className="h-4 w-4 text-amber-700 dark:text-[#e0a243]" />
              <div className="mt-2 text-sm font-bold text-slate-900 dark:text-white">{card.title}</div>
              <p className="mt-1 text-xs text-slate-500 dark:text-[#8b949e]">{card.desc}</p>
            </Link>
          );
        })}
      </div>
    </div>
  );
}
