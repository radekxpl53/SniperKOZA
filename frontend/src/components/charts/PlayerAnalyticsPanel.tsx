import { useMemo, useState } from "react";
import type { PlayerMatchHistoryItem } from "../../types/matches";

type TrendMetric = "adr" | "kast" | "impactRating";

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

interface PlayerAnalyticsPanelProps {
  history: PlayerMatchHistoryItem[];
}

export function PlayerAnalyticsPanel({ history }: PlayerAnalyticsPanelProps) {
  const [metric, setMetric] = useState<TrendMetric>("adr");
  const [hoveredIdx, setHoveredIdx] = useState<number | null>(null);

  // Kolejnosc chronologiczna (od najstarszego do najnowszego) dla wykresu trendu
  const chronological = useMemo(() => [...history].reverse(), [history]);

  const sideStats = useMemo(() => {
    const calc = (side: "CT" | "T") => {
      const subset = history.filter((h) => (h.teamSide ?? "CT").toUpperCase() === side);
      const count = subset.length;
      if (count === 0) return null;
      const wins = subset.filter((h) => h.wonMatch).length;
      const kills = subset.reduce((acc, h) => acc + h.kills, 0);
      const deaths = subset.reduce((acc, h) => acc + h.deaths, 0);
      return {
        side,
        count,
        winRate: (wins / count) * 100,
        kd: deaths > 0 ? kills / deaths : kills,
        adr: subset.reduce((acc, h) => acc + h.adr, 0) / count,
        kast: subset.reduce((acc, h) => acc + h.kast, 0) / count,
        hs: subset.reduce((acc, h) => acc + h.headshotPercent, 0) / count
      };
    };
    return [calc("CT"), calc("T")];
  }, [history]);

  const mapStats = useMemo(() => {
    const groups = new Map<string, PlayerMatchHistoryItem[]>();
    for (const item of history) {
      const key = item.mapName.toLowerCase();
      groups.set(key, [...(groups.get(key) ?? []), item]);
    }
    return [...groups.entries()]
      .map(([mapName, items]) => {
        const wins = items.filter((i) => i.wonMatch).length;
        return {
          mapName,
          count: items.length,
          winRate: (wins / items.length) * 100,
          adr: items.reduce((a, i) => a + i.adr, 0) / items.length,
          kast: items.reduce((a, i) => a + i.kast, 0) / items.length
        };
      })
      .sort((a, b) => b.count - a.count || b.winRate - a.winRate)
      .slice(0, 6);
  }, [history]);

  const weaponStats = useMemo(() => {
    const groups = new Map<string, PlayerMatchHistoryItem[]>();
    for (const item of history) {
      const key = item.dominantWeaponCategory ?? "Rifle";
      groups.set(key, [...(groups.get(key) ?? []), item]);
    }
    return [...groups.entries()]
      .map(([weapon, items]) => ({
        weapon,
        count: items.length,
        share: (items.length / Math.max(history.length, 1)) * 100,
        winRate: (items.filter((i) => i.wonMatch).length / items.length) * 100
      }))
      .sort((a, b) => b.count - a.count);
  }, [history]);

  if (history.length === 0) {
    return null;
  }

  // Geometria wykresu trendu SVG
  const width = 560;
  const height = 132;
  const padX = 28;
  const padY = 18;
  const values = chronological.map((item) => item[metric]);
  const rawMin = Math.min(...values);
  const rawMax = Math.max(...values);
  const minVal = metric === "impactRating" ? Math.max(0, rawMin - 0.15) : Math.max(0, rawMin - 8);
  const maxVal = metric === "impactRating" ? rawMax + 0.15 : rawMax + 8;
  const span = Math.max(maxVal - minVal, 0.01);

  const ptX = (i: number) =>
    chronological.length === 1
      ? width / 2
      : padX + (i / (chronological.length - 1)) * (width - padX * 2);
  const ptY = (val: number) => height - padY - ((val - minVal) / span) * (height - padY * 2);

  const lineColor =
    metric === "adr" ? "#e0a243" : metric === "kast" ? "#5b9bd5" : "#3fb950";

  const polyline = chronological
    .map((item, idx) => `${ptX(idx).toFixed(1)},${ptY(item[metric]).toFixed(1)}`)
    .join(" ");

  const hovered = hoveredIdx !== null ? chronological[hoveredIdx] : null;

  return (
    <div className="space-y-4 border-t border-slate-200 pt-4 dark:border-[#1e2631]">
      {/* Trend formy + CT vs T */}
      <div className="grid gap-4 lg:grid-cols-12">
        <div className="rounded-md border border-slate-200 bg-slate-50 p-3 lg:col-span-7 dark:border-[#1e2631] dark:bg-[#0d1117]">
          <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
            <div className="text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
              Form Trend ({chronological.length} matches)
            </div>
            <div className="flex gap-1">
              {(
                [
                  ["adr", "ADR"],
                  ["kast", "KAST"],
                  ["impactRating", "Impact"]
                ] as const
              ).map(([key, lbl]) => (
                <button
                  key={key}
                  type="button"
                  onClick={() => setMetric(key)}
                  className={`rounded px-2 py-0.5 text-[10px] font-semibold transition ${
                    metric === key
                      ? "bg-[#e0a243] text-[#0b0e13]"
                      : "text-slate-500 hover:bg-slate-200 dark:text-[#8b949e] dark:hover:bg-[#1f2630]"
                  }`}
                >
                  {lbl}
                </button>
              ))}
            </div>
          </div>

          <svg viewBox={`0 0 ${width} ${height}`} className="h-32 w-full">
            {[0, 0.5, 1].map((t) => {
              const y = padY + t * (height - padY * 2);
              const val = maxVal - t * span;
              return (
                <g key={t}>
                  <line
                    x1={padX}
                    x2={width - padX}
                    y1={y}
                    y2={y}
                    className="stroke-slate-200 dark:stroke-[#1e2631]"
                    strokeDasharray="3 3"
                  />
                  <text
                    x={2}
                    y={y + 3}
                    className="fill-slate-400 text-[9px] tabular-nums dark:fill-[#6e7681]"
                  >
                    {metric === "impactRating" ? val.toFixed(1) : val.toFixed(0)}
                  </text>
                </g>
              );
            })}

            {chronological.length > 1 && (
              <polyline
                fill="none"
                stroke={lineColor}
                strokeWidth="2"
                points={polyline}
              />
            )}

            {chronological.map((item, idx) => {
              const x = ptX(idx);
              const y = ptY(item[metric]);
              return (
                <g
                  key={item.matchRecordId}
                  onMouseEnter={() => setHoveredIdx(idx)}
                  onMouseLeave={() => setHoveredIdx(null)}
                  className="cursor-pointer"
                >
                  <circle cx={x} cy={y} r="10" fill="transparent" />
                  <circle
                    cx={x}
                    cy={y}
                    r={hoveredIdx === idx ? 4.5 : 3}
                    fill={item.wonMatch ? "#3fb950" : "#f85149"}
                    stroke="#0d1117"
                    strokeWidth="1.5"
                  />
                </g>
              );
            })}
          </svg>

          <div className="mt-1 flex min-h-4 items-center justify-between text-[10px] text-slate-500 dark:text-[#8b949e]">
            {hovered ? (
              <span>
                <strong className={hovered.wonMatch ? "text-[#3fb950]" : "text-[#f85149]"}>
                  {hovered.wonMatch ? "WIN" : "LOSS"}
                </strong>{" "}
                &middot; {labelMap(hovered.mapName)} ({hovered.scoreTeamA}:{hovered.scoreTeamB}) &middot;{" "}
                {metric === "impactRating"
                  ? hovered.impactRating.toFixed(2)
                  : metric === "kast"
                    ? `${hovered.kast.toFixed(1)}%`
                    : `${hovered.adr.toFixed(1)} ADR`}
              </span>
            ) : (
              <span>Hover dots to inspect match stats (green = win, red = loss)</span>
            )}
          </div>
        </div>

        {/* CT vs T Side Split */}
        <div className="grid gap-2.5 lg:col-span-5 sm:grid-cols-2 lg:grid-cols-1">
          {sideStats.map((st) => {
            if (!st) return null;
            const isCt = st.side === "CT";
            return (
              <div
                key={st.side}
                className="rounded-md border border-slate-200 bg-slate-50 p-3 dark:border-[#1e2631] dark:bg-[#0d1117]"
              >
                <div className="mb-1.5 flex items-center justify-between text-[11px] font-bold">
                  <span className={isCt ? "text-[#7db6eb]" : "text-[#e6b35c]"}>
                    {isCt ? "CT Side" : "T Side"} ({st.count})
                  </span>
                  <span className="tabular-nums text-slate-900 dark:text-white">
                    {st.winRate.toFixed(0)}% WR
                  </span>
                </div>
                <div className="mb-2 h-1.5 w-full overflow-hidden rounded-full bg-slate-200 dark:bg-[#1e2631]">
                  <div
                    className={`h-full ${isCt ? "bg-[#5b9bd5]" : "bg-[#e0a243]"}`}
                    style={{ width: `${Math.min(100, st.winRate)}%` }}
                  />
                </div>
                <div className="grid grid-cols-4 gap-2 text-[10px] tabular-nums">
                  <div>
                    <div className="text-slate-400 dark:text-[#6e7681]">K/D</div>
                    <div className="font-bold">{st.kd.toFixed(2)}</div>
                  </div>
                  <div>
                    <div className="text-slate-400 dark:text-[#6e7681]">ADR</div>
                    <div className="font-bold">{st.adr.toFixed(1)}</div>
                  </div>
                  <div>
                    <div className="text-slate-400 dark:text-[#6e7681]">KAST</div>
                    <div className="font-bold">{st.kast.toFixed(0)}%</div>
                  </div>
                  <div>
                    <div className="text-slate-400 dark:text-[#6e7681]">HS%</div>
                    <div className="font-bold">{st.hs.toFixed(0)}%</div>
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      </div>

      {/* Per-map breakdown + Weapon breakdown */}
      <div className="grid gap-4 lg:grid-cols-12">
        <div className="rounded-md border border-slate-200 bg-slate-50 p-3 lg:col-span-8 dark:border-[#1e2631] dark:bg-[#0d1117]">
          <div className="mb-2.5 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
            Map Pool Performance
          </div>
          <div className="grid gap-2 sm:grid-cols-2 md:grid-cols-3">
            {mapStats.map((m) => (
              <div
                key={m.mapName}
                className="relative overflow-hidden rounded border border-white/10 bg-[#0b0e13] px-3 py-2 text-white"
              >
                <img
                  src={MAP_IMAGE[m.mapName] ?? "/maps/de_mirage.jpg"}
                  alt={m.mapName}
                  className="absolute inset-0 h-full w-full object-cover opacity-35"
                />
                <div className="absolute inset-0 bg-gradient-to-r from-[#0b0e13]/90 via-[#0b0e13]/70 to-[#0b0e13]/50" />
                <div className="relative">
                  <div className="flex items-center justify-between text-xs font-bold">
                    <span>{labelMap(m.mapName)}</span>
                    <span className={m.winRate >= 50 ? "text-[#3fb950]" : "text-[#f85149]"}>
                      {m.winRate.toFixed(0)}%
                    </span>
                  </div>
                  <div className="mt-1 flex items-center justify-between text-[10px] text-white/75 tabular-nums">
                    <span>{m.count}m</span>
                    <span>{m.adr.toFixed(0)} ADR</span>
                    <span>{m.kast.toFixed(0)}% KAST</span>
                  </div>
                </div>
              </div>
            ))}
          </div>
        </div>

        <div className="rounded-md border border-slate-200 bg-slate-50 p-3 lg:col-span-4 dark:border-[#1e2631] dark:bg-[#0d1117]">
          <div className="mb-2.5 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
            Weapon Category Share
          </div>
          <div className="space-y-2">
            {weaponStats.map((w) => (
              <div key={w.weapon} className="text-[11px]">
                <div className="mb-0.5 flex items-center justify-between tabular-nums">
                  <span className="font-semibold text-slate-700 dark:text-[#e6edf3]">{w.weapon}</span>
                  <span className="text-slate-500 dark:text-[#8b949e]">
                    {w.count}m &middot; {w.winRate.toFixed(0)}% WR
                  </span>
                </div>
                <div className="h-1.5 w-full overflow-hidden rounded-full bg-slate-200 dark:bg-[#1e2631]">
                  <div className="h-full bg-[#e0a243]" style={{ width: `${Math.max(5, w.share)}%` }} />
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
