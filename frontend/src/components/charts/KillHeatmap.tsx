import { Pause, Play } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { useAsyncAction } from "../../hooks/useAsyncAction";
import {
  fetchSampleDemoHeatmap,
  fetchSampleDemoRoundReplay,
  fetchSampleDemos
} from "../../services/matchesApi";
import type { DemoHeatmapResponse, RoundReplayResponse, SampleDemoInfo } from "../../types/matches";

type ViewMode = "kills" | "deaths" | "both";
type SideFilter = "ALL" | "CT" | "T";
type RenderStyle = "dots" | "heat";
type RadarLevel = "upper" | "lower";

function reasonGlyph(reason: string): string {
  if (reason === "bomb") return "B";
  if (reason === "defuse") return "D";
  if (reason === "time") return "T";
  return "•";
}

export function KillHeatmap() {
  const [demos, setDemos] = useState<SampleDemoInfo[]>([]);
  const [selectedFile, setSelectedFile] = useState<string>("");
  const [heatmap, setHeatmap] = useState<DemoHeatmapResponse | null>(null);

  const [viewMode, setViewMode] = useState<ViewMode>("both");
  const [renderStyle, setRenderStyle] = useState<RenderStyle>("dots");
  const [radarLevel, setRadarLevel] = useState<RadarLevel>("upper");
  const [sideFilter, setSideFilter] = useState<SideFilter>("ALL");
  const [playerFilter, setPlayerFilter] = useState<string>("ALL");
  const [roundFilter, setRoundFilter] = useState<number>(0);
  const [openingOnly, setOpeningOnly] = useState<boolean>(false);
  const [showDuelLines, setShowDuelLines] = useState<boolean>(false);
  const [showUtility, setShowUtility] = useState<boolean>(false);

  // 2D Mini-Replay state
  const [replay, setReplay] = useState<RoundReplayResponse | null>(null);
  const [replayFrameIdx, setReplayFrameIdx] = useState<number>(0);
  const [isPlaying, setIsPlaying] = useState<boolean>(false);
  const [playSpeed, setPlaySpeed] = useState<number>(2);

  const listAction = useAsyncAction(async () => {
    const res = await fetchSampleDemos();
    setDemos(res.demos);
    if (res.demos.length > 0) {
      setSelectedFile(res.demos[0].fileName);
    }
  });

  const loadHeatmapAction = useAsyncAction(async (fileName: string) => {
    const data = await fetchSampleDemoHeatmap(fileName);
    setHeatmap(data);
    setPlayerFilter("ALL");
    setRoundFilter(0);
    setRadarLevel("upper");
    setReplay(null);
    setIsPlaying(false);
  });

  const loadReplayAction = useAsyncAction(async (params: { file: string; round: number }) => {
    const data = await fetchSampleDemoRoundReplay(params.file, params.round);
    setReplay(data);
    setReplayFrameIdx(0);
    setIsPlaying(true);
  });

  useEffect(() => {
    void listAction.execute();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  useEffect(() => {
    if (selectedFile) {
      void loadHeatmapAction.execute(selectedFile);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [selectedFile]);

  // Clear replay when changing round filter
  useEffect(() => {
    if (replay && replay.round !== roundFilter) {
      setReplay(null);
      setIsPlaying(false);
    }
  }, [roundFilter, replay]);

  // Playback timer
  useEffect(() => {
    if (!isPlaying || !replay || replay.frames.length === 0) return;
    const intervalMs = Math.max(40, Math.round(250 / playSpeed));
    const timer = window.setInterval(() => {
      setReplayFrameIdx((prev) => {
        if (prev >= replay.frames.length - 1) {
          setIsPlaying(false);
          return prev;
        }
        return prev + 1;
      });
    }, intervalMs);
    return () => window.clearInterval(timer);
  }, [isPlaying, replay, playSpeed]);

  const maxRound = useMemo(
    () => (heatmap ? Math.max(0, ...heatmap.events.map((e) => e.round)) : 0),
    [heatmap]
  );

  const filteredEvents = useMemo(() => {
    if (!heatmap) return [];
    return heatmap.events.filter((ev) => {
      if (openingOnly && !ev.isOpening) return false;
      if (roundFilter > 0 && ev.round !== roundFilter) return false;
      if (heatmap.lowerRadarImageUrl && ev.level && ev.level !== radarLevel) return false;
      if (playerFilter !== "ALL") {
        const matchesKiller = ev.attackerSteamId === playerFilter;
        const matchesVictim = ev.victimSteamId === playerFilter;
        if (viewMode === "kills" && !matchesKiller) return false;
        if (viewMode === "deaths" && !matchesVictim) return false;
        if (viewMode === "both" && !matchesKiller && !matchesVictim) return false;
      }
      if (sideFilter !== "ALL") {
        if (viewMode === "kills" && ev.attackerSide !== sideFilter) return false;
        if (viewMode === "deaths" && ev.victimSide !== sideFilter) return false;
        if (viewMode === "both" && ev.attackerSide !== sideFilter && ev.victimSide !== sideFilter) {
          return false;
        }
      }
      return true;
    });
  }, [heatmap, openingOnly, roundFilter, radarLevel, playerFilter, sideFilter, viewMode]);

  const filteredUtility = useMemo(() => {
    if (!heatmap?.utilityEvents || !showUtility) return [];
    return heatmap.utilityEvents.filter((u) => {
      if (roundFilter > 0 && u.round !== roundFilter) return false;
      if (heatmap.lowerRadarImageUrl && u.level && u.level !== radarLevel) return false;
      return true;
    });
  }, [heatmap, showUtility, roundFilter, radarLevel]);

  const activeRadarUrl =
    radarLevel === "lower" && heatmap?.lowerRadarImageUrl
      ? heatmap.lowerRadarImageUrl
      : heatmap?.radarImageUrl ?? null;

  const currentReplayFrame = replay?.frames[replayFrameIdx] ?? null;
  const currentKillsSoFar = useMemo(() => {
    if (!replay || !currentReplayFrame) return [];
    return replay.kills.filter((k) => k.tick <= currentReplayFrame.tick);
  }, [replay, currentReplayFrame]);

  const hsCount = filteredEvents.filter((e) => e.headshot).length;
  const smokeCount = filteredEvents.filter((e) => e.throughSmoke).length;
  const wallbangCount = filteredEvents.filter((e) => e.wallbang).length;
  const blindCount = filteredEvents.filter((e) => e.blind).length;
  const noScopeCount = filteredEvents.filter((e) => e.noScope).length;

  const timeline = heatmap?.roundTimeline ?? [];
  const economySummary = heatmap?.economySummary ?? [];
  const aimStats = heatmap?.aimStats ?? [];
  const clutchSummary = heatmap?.clutchSummary ?? [];
  const flashStats = heatmap?.flashStats ?? [];
  const topDuels = heatmap?.topDuels ?? [];

  return (
    <div className="space-y-4">
      <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="text-xs font-bold tracking-wider text-slate-700 uppercase dark:text-[#c9d1d9]">
              2D Tactical Radar, Mini-Replay &amp; Insights
            </h2>
            <p className="text-[11px] text-slate-500 dark:text-[#8b949e]">
              Real positions, round playback, economy buy tiers, counter-strafing, clutches, flashes, and utility pops from .dem
            </p>
          </div>

          <div className="flex items-center gap-3">
            {heatmap?.lowerRadarImageUrl && (
              <div className="inline-flex rounded-md border border-slate-200 bg-slate-50 p-0.5 text-[10px] font-semibold dark:border-[#2a3340] dark:bg-[#0d1117]">
                {(["upper", "lower"] as const).map((lvl) => (
                  <button
                    key={lvl}
                    type="button"
                    onClick={() => setRadarLevel(lvl)}
                    className={`rounded px-2 py-0.5 uppercase ${
                      radarLevel === lvl ? "bg-[#e0a243] text-[#0b0e13]" : "text-slate-500 dark:text-[#8b949e]"
                    }`}
                  >
                    {lvl}
                  </button>
                ))}
              </div>
            )}

            {heatmap && (
              <div className="flex items-center gap-1.5 text-[11px] font-medium text-slate-600 dark:text-[#8b949e]">
                <span className={`h-2 w-2 rounded-full ${heatmap.fromCache ? "bg-[#e0a243]" : "bg-[#3fb950]"}`} />
                <span>{heatmap.fromCache ? "Cached" : `${heatmap.totalKills} duels`}</span>
              </div>
            )}
          </div>
        </div>

        {(listAction.errorMessage || loadHeatmapAction.errorMessage || loadReplayAction.errorMessage) && (
          <div className="mb-3 rounded-md border border-[#f85149]/40 bg-[#f85149]/10 px-3 py-2 text-xs text-rose-700 dark:text-[#f85149]">
            {loadReplayAction.errorMessage ?? loadHeatmapAction.errorMessage ?? listAction.errorMessage}
          </div>
        )}

        {/* Round-by-Round Momentum Timeline */}
        {timeline.length > 0 && (
          <div className="mb-4 rounded-md border border-slate-200 bg-slate-50 p-3 dark:border-[#1e2631] dark:bg-[#0d1117]">
            <div className="mb-2 flex flex-wrap items-center justify-between gap-2 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
              <span>Round Momentum Timeline (click round to inspect or play 2D replay)</span>
              <div className="flex items-center gap-2">
                {roundFilter > 0 && selectedFile && (
                  <button
                    type="button"
                    disabled={loadReplayAction.isPending}
                    onClick={() => void loadReplayAction.execute({ file: selectedFile, round: roundFilter })}
                    className="inline-flex items-center gap-1 rounded bg-[#e0a243] px-2 py-0.5 text-[10px] font-bold text-[#0b0e13] transition hover:bg-[#e9b35d]"
                  >
                    <Play className="h-3 w-3" />
                    {loadReplayAction.isPending ? "Loading..." : `Play R${roundFilter} Replay`}
                  </button>
                )}
                {roundFilter > 0 && (
                  <button
                    type="button"
                    onClick={() => setRoundFilter(0)}
                    className="text-amber-700 hover:underline dark:text-[#e0a243]"
                  >
                    All rounds
                  </button>
                )}
              </div>
            </div>
            <div className="flex gap-1 overflow-x-auto pb-1">
              {timeline.map((r) => {
                const isCt = r.winner === "CT";
                const isActive = roundFilter === r.round;
                const bestMk = r.multiKills[0];
                const econTip = r.ctEquip && r.tEquip ? ` · CT $${r.ctEquip} (${r.ctBuy}) vs T $${r.tEquip} (${r.tBuy})` : "";
                return (
                  <button
                    key={r.round}
                    type="button"
                    onClick={() => setRoundFilter(isActive ? 0 : r.round)}
                    title={`R${r.round} · ${r.winner} (${r.reason})${bestMk ? ` · ${bestMk.name} ${bestMk.kills}K` : ""}${econTip}`}
                    className={`flex min-w-[30px] flex-col items-center rounded border px-1 py-1 text-[9px] font-bold transition ${
                      isActive ? "ring-1 ring-[#e0a243]" : ""
                    } ${
                      isCt
                        ? "border-[#5b9bd5]/40 bg-[#5b9bd5]/15 text-sky-800 dark:text-[#7db6eb]"
                        : "border-[#e0a243]/40 bg-[#e0a243]/15 text-amber-800 dark:text-[#e6b35c]"
                    } ${r.round === 13 ? "ml-2" : ""}`}
                  >
                    <span>{r.round}</span>
                    <span className="text-[8px] opacity-80">{reasonGlyph(r.reason)}</span>
                    {bestMk ? (
                      <span className="mt-0.5 rounded bg-black/30 px-0.5 text-[7px] text-white">
                        {bestMk.kills === 5 ? "ACE" : `${bestMk.kills}K`}
                      </span>
                    ) : (
                      <span className="mt-0.5 h-[10px]" />
                    )}
                  </button>
                );
              })}
            </div>
          </div>
        )}

        {demos.length === 0 ? (
          <div className="rounded-md border border-dashed border-slate-300 py-10 text-center text-xs text-slate-500 dark:border-[#2a3340] dark:text-[#8b949e]">
            {listAction.isPending ? "Scanning replay files..." : "No replay .dem files available."}
          </div>
        ) : (
          <div className="grid gap-5 lg:grid-cols-12">
            {/* Radar Canvas */}
            <div className="lg:col-span-7">
              <div className="relative mx-auto aspect-square w-full max-w-[560px] overflow-hidden rounded-md border border-slate-300 bg-[#0b0e13] dark:border-[#1e2631]">
                {activeRadarUrl ? (
                  <img
                    src={activeRadarUrl}
                    alt={heatmap?.mapName ?? "radar"}
                    className="h-full w-full object-contain opacity-90"
                  />
                ) : (
                  <div className="flex h-full items-center justify-center text-xs text-[#8b949e]">
                    No radar image for {heatmap?.mapName ?? "map"}
                  </div>
                )}

                <svg viewBox="0 0 1000 1000" className="absolute inset-0 h-full w-full">
                  <defs>
                    <radialGradient id="heatCt">
                      <stop offset="0%" stopColor="#5b9bd5" stopOpacity="0.48" />
                      <stop offset="100%" stopColor="#5b9bd5" stopOpacity="0" />
                    </radialGradient>
                    <radialGradient id="heatT">
                      <stop offset="0%" stopColor="#e0a243" stopOpacity="0.48" />
                      <stop offset="100%" stopColor="#e0a243" stopOpacity="0" />
                    </radialGradient>
                    <radialGradient id="heatDeath">
                      <stop offset="0%" stopColor="#f85149" stopOpacity="0.42" />
                      <stop offset="100%" stopColor="#f85149" stopOpacity="0" />
                    </radialGradient>
                  </defs>

                  {replay && currentReplayFrame ? (
                    <>
                      {currentKillsSoFar.map((k, idx) => (
                        <g key={`rk-${idx}`}>
                          <line x1={k.x * 1000 - 6} y1={k.y * 1000 - 6} x2={k.x * 1000 + 6} y2={k.y * 1000 + 6} stroke="#f85149" strokeWidth="2.5" />
                          <line x1={k.x * 1000 + 6} y1={k.y * 1000 - 6} x2={k.x * 1000 - 6} y2={k.y * 1000 + 6} stroke="#f85149" strokeWidth="2.5" />
                        </g>
                      ))}
                      {currentReplayFrame.players.map((p, idx) => {
                        if (!p.alive) return null;
                        const cx = p.x * 1000;
                        const cy = p.y * 1000;
                        const rad = (-p.yaw * Math.PI) / 180;
                        const fx = cx + Math.cos(rad) * 18;
                        const fy = cy + Math.sin(rad) * 18;
                        const isCt = p.side === "CT";
                        return (
                          <g key={`rp-${idx}`}>
                            <line x1={cx} y1={cy} x2={fx} y2={fy} stroke="#ffffff" strokeWidth="2" strokeOpacity="0.8" />
                            <circle
                              cx={cx}
                              cy={cy}
                              r="10"
                              fill={isCt ? "#5b9bd5" : "#e0a243"}
                              stroke="#0b0e13"
                              strokeWidth="2"
                            />
                            <text x={cx} y={cy - 14} textAnchor="middle" className="fill-white text-[13px] font-bold" style={{ textShadow: "0 1px 2px #000" }}>
                              {p.name.slice(0, 8)}
                            </text>
                          </g>
                        );
                      })}
                    </>
                  ) : (
                    <>
                      {filteredUtility.map((u, idx) => (
                        <circle
                          key={`u-${idx}`}
                          cx={u.x * 1000}
                          cy={u.y * 1000}
                          r={u.type === "smoke" ? 26 : u.type === "molotov" ? 20 : 12}
                          fill={
                            u.type === "smoke"
                              ? "#94a3b8"
                              : u.type === "molotov"
                                ? "#f97316"
                                : u.type === "he"
                                  ? "#ef4444"
                                  : "#fef08a"
                          }
                          fillOpacity={u.type === "smoke" ? 0.25 : 0.28}
                          stroke={u.type === "flash" ? "#fde047" : "none"}
                          strokeWidth="1"
                        />
                      ))}

                      {showDuelLines &&
                        filteredEvents.map((ev, idx) => (
                          <line
                            key={`ln-${idx}`}
                            x1={ev.attackerX * 1000}
                            y1={ev.attackerY * 1000}
                            x2={ev.victimX * 1000}
                            y2={ev.victimY * 1000}
                            stroke={ev.attackerSide === "CT" ? "#5b9bd5" : "#e0a243"}
                            strokeOpacity="0.38"
                            strokeWidth="1.6"
                          />
                        ))}

                      {renderStyle === "heat" ? (
                        <>
                          {(viewMode === "kills" || viewMode === "both") &&
                            filteredEvents.map((ev, idx) => (
                              <circle
                                key={`hk-${idx}`}
                                cx={ev.attackerX * 1000}
                                cy={ev.attackerY * 1000}
                                r="42"
                                fill={ev.attackerSide === "CT" ? "url(#heatCt)" : "url(#heatT)"}
                              />
                            ))}
                          {(viewMode === "deaths" || viewMode === "both") &&
                            filteredEvents.map((ev, idx) => (
                              <circle
                                key={`hd-${idx}`}
                                cx={ev.victimX * 1000}
                                cy={ev.victimY * 1000}
                                r="36"
                                fill="url(#heatDeath)"
                              />
                            ))}
                        </>
                      ) : (
                        <>
                          {(viewMode === "kills" || viewMode === "both") &&
                            filteredEvents.map((ev, idx) => (
                              <circle
                                key={`k-${idx}`}
                                cx={ev.attackerX * 1000}
                                cy={ev.attackerY * 1000}
                                r={ev.isOpening ? 8.5 : ev.headshot ? 7 : 5.5}
                                fill={ev.attackerSide === "CT" ? "#5b9bd5" : "#e0a243"}
                                fillOpacity="0.82"
                                stroke={ev.isOpening ? "#ffffff" : "#0b0e13"}
                                strokeWidth={ev.isOpening ? 2 : 1.2}
                              >
                                <title>
                                  R{ev.round}: {ev.attackerName} ({ev.weapon}) → {ev.victimName}
                                  {ev.headshot ? " [HS]" : ""}
                                  {ev.throughSmoke ? " [SMOKE]" : ""}
                                  {ev.wallbang ? " [WALLBANG]" : ""}
                                  {ev.blind ? " [BLIND]" : ""}
                                  {ev.noScope ? " [NOSCOPE]" : ""}
                                  {ev.isOpening ? " [OPENING]" : ""}
                                </title>
                              </circle>
                            ))}

                          {(viewMode === "deaths" || viewMode === "both") &&
                            filteredEvents.map((ev, idx) => {
                              const cx = ev.victimX * 1000;
                              const cy = ev.victimY * 1000;
                              return (
                                <g key={`d-${idx}`}>
                                  <line x1={cx - 4.5} y1={cy - 4.5} x2={cx + 4.5} y2={cy + 4.5} stroke="#f85149" strokeWidth="2" strokeOpacity="0.88" />
                                  <line x1={cx + 4.5} y1={cy - 4.5} x2={cx - 4.5} y2={cy + 4.5} stroke="#f85149" strokeWidth="2" strokeOpacity="0.88" />
                                </g>
                              );
                            })}
                        </>
                      )}
                    </>
                  )}
                </svg>

                {(loadHeatmapAction.isPending || loadReplayAction.isPending) && (
                  <div className="absolute inset-0 flex items-center justify-center bg-black/55 text-xs font-semibold text-white">
                    Parsing demo events...
                  </div>
                )}
              </div>

              {/* Mini-Replay controls */}
              {replay && replay.frames.length > 0 ? (
                <div className="mx-auto mt-2.5 flex max-w-[560px] flex-wrap items-center gap-3 rounded-md border border-slate-200 bg-slate-50 px-3 py-2 dark:border-[#1e2631] dark:bg-[#0d1117]">
                  <button
                    type="button"
                    onClick={() => setIsPlaying((p) => !p)}
                    className="inline-flex h-7 w-7 items-center justify-center rounded bg-[#e0a243] text-[#0b0e13]"
                  >
                    {isPlaying ? <Pause className="h-3.5 w-3.5" /> : <Play className="h-3.5 w-3.5" />}
                  </button>
                  <input
                    type="range"
                    min={0}
                    max={replay.frames.length - 1}
                    value={replayFrameIdx}
                    onChange={(e) => {
                      setIsPlaying(false);
                      setReplayFrameIdx(Number(e.target.value));
                    }}
                    className="flex-1 accent-[#e0a243]"
                  />
                  <span className="font-mono text-[11px] tabular-nums">
                    {(currentReplayFrame?.sec ?? 0).toFixed(1)}s / {replay.durationSec.toFixed(0)}s
                  </span>
                  <select
                    value={playSpeed}
                    onChange={(e) => setPlaySpeed(Number(e.target.value))}
                    className="rounded border border-slate-300 bg-white px-1.5 py-0.5 text-[10px] dark:border-[#2a3340] dark:bg-[#11161d]"
                  >
                    <option value={1}>1×</option>
                    <option value={2}>2×</option>
                    <option value={4}>4×</option>
                  </select>
                  <button
                    type="button"
                    onClick={() => {
                      setReplay(null);
                      setIsPlaying(false);
                    }}
                    className="text-[10px] font-semibold text-slate-500 hover:text-white"
                  >
                    Exit replay
                  </button>
                </div>
              ) : (
                <div className="mx-auto mt-2 flex max-w-[560px] flex-wrap items-center justify-between gap-2 text-[10px] text-slate-500 dark:text-[#8b949e]">
                  <div className="flex flex-wrap items-center gap-3">
                    <span className="inline-flex items-center gap-1"><span className="h-2 w-2 rounded-full bg-[#5b9bd5]" /> CT kill</span>
                    <span className="inline-flex items-center gap-1"><span className="h-2 w-2 rounded-full bg-[#e0a243]" /> T kill</span>
                    <span className="inline-flex items-center gap-1 text-rose-600 dark:text-[#f85149]">× Death</span>
                  </div>
                  <span className="tabular-nums">
                    {filteredEvents.length} duels &middot; {hsCount} HS &middot; {smokeCount} smoke &middot; {wallbangCount} wallbang &middot; {blindCount} blind &middot; {noScopeCount} noscope
                  </span>
                </div>
              )}
            </div>

            {/* Controls & Weapons */}
            <div className="space-y-3.5 lg:col-span-5">
              <label className="block">
                <span className="mb-1 block text-[11px] font-medium text-slate-600 dark:text-[#8b949e]">
                  Replay
                </span>
                <select
                  value={selectedFile}
                  onChange={(e) => setSelectedFile(e.target.value)}
                  className="w-full rounded-md border border-slate-300 bg-white px-2.5 py-2 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
                >
                  {demos.map((d, idx) => {
                    const cleanMap = d.mapName.replace(/^de_/, "");
                    const label = cleanMap.charAt(0).toUpperCase() + cleanMap.slice(1);
                    return (
                      <option key={d.fileName} value={d.fileName}>
                        {label} &middot; Replay #{idx + 1} ({d.sizeMb} MB)
                      </option>
                    );
                  })}
                </select>
              </label>

              <div className="grid grid-cols-3 gap-2">
                <div>
                  <div className="mb-1 text-[10px] font-medium text-slate-500 dark:text-[#8b949e]">Style</div>
                  <div className="flex rounded-md border border-slate-200 bg-slate-50 p-0.5 dark:border-[#2a3340] dark:bg-[#0d1117]">
                    {(["dots", "heat"] as const).map((st) => (
                      <button
                        key={st}
                        type="button"
                        onClick={() => setRenderStyle(st)}
                        className={`flex-1 rounded py-1 text-[10px] font-semibold uppercase ${
                          renderStyle === st ? "bg-[#e0a243] text-[#0b0e13]" : "text-slate-500 dark:text-[#8b949e]"
                        }`}
                      >
                        {st}
                      </button>
                    ))}
                  </div>
                </div>
                <div>
                  <div className="mb-1 text-[10px] font-medium text-slate-500 dark:text-[#8b949e]">Layer</div>
                  <div className="flex rounded-md border border-slate-200 bg-slate-50 p-0.5 dark:border-[#2a3340] dark:bg-[#0d1117]">
                    {(["both", "kills", "deaths"] as const).map((m) => (
                      <button
                        key={m}
                        type="button"
                        onClick={() => setViewMode(m)}
                        className={`flex-1 rounded py-1 text-[9px] font-semibold uppercase ${
                          viewMode === m ? "bg-[#e0a243] text-[#0b0e13]" : "text-slate-500 dark:text-[#8b949e]"
                        }`}
                      >
                        {m}
                      </button>
                    ))}
                  </div>
                </div>
                <div>
                  <div className="mb-1 text-[10px] font-medium text-slate-500 dark:text-[#8b949e]">Side</div>
                  <div className="flex rounded-md border border-slate-200 bg-slate-50 p-0.5 dark:border-[#2a3340] dark:bg-[#0d1117]">
                    {(["ALL", "CT", "T"] as const).map((s) => (
                      <button
                        key={s}
                        type="button"
                        onClick={() => setSideFilter(s)}
                        className={`flex-1 rounded py-1 text-[10px] font-semibold ${
                          sideFilter === s
                            ? s === "CT"
                              ? "bg-[#5b9bd5] text-[#0b0e13]"
                              : "bg-[#e0a243] text-[#0b0e13]"
                            : "text-slate-500 dark:text-[#8b949e]"
                        }`}
                      >
                        {s}
                      </button>
                    ))}
                  </div>
                </div>
              </div>

              {heatmap && (
                <>
                  <label className="block">
                    <span className="mb-1 block text-[11px] font-medium text-slate-600 dark:text-[#8b949e]">
                      Player filter
                    </span>
                    <select
                      value={playerFilter}
                      onChange={(e) => setPlayerFilter(e.target.value)}
                      className="w-full rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#0d1117]"
                    >
                      <option value="ALL">All players ({heatmap.players.length})</option>
                      {heatmap.players.map((p) => (
                        <option key={p.steamId64} value={p.steamId64}>
                          {p.name}
                        </option>
                      ))}
                    </select>
                  </label>

                  <div>
                    <div className="mb-1 flex items-center justify-between text-[11px]">
                      <span className="text-slate-600 dark:text-[#8b949e]">Round</span>
                      <strong className="tabular-nums text-amber-700 dark:text-[#e0a243]">
                        {roundFilter === 0 ? "All rounds" : `Round ${roundFilter}`}
                      </strong>
                    </div>
                    <input
                      type="range"
                      min={0}
                      max={maxRound}
                      value={roundFilter}
                      onChange={(e) => setRoundFilter(Number(e.target.value))}
                      className="w-full accent-[#e0a243]"
                    />
                  </div>

                  <div className="flex flex-wrap gap-3 text-[11px] text-slate-700 dark:text-[#c9d1d9]">
                    <label className="flex cursor-pointer items-center gap-1.5">
                      <input type="checkbox" checked={openingOnly} onChange={(e) => setOpeningOnly(e.target.checked)} className="accent-[#e0a243]" />
                      <span>Opening kills only</span>
                    </label>
                    <label className="flex cursor-pointer items-center gap-1.5">
                      <input type="checkbox" checked={showDuelLines} onChange={(e) => setShowDuelLines(e.target.checked)} className="accent-[#e0a243]" />
                      <span>Duel lines</span>
                    </label>
                    <label className="flex cursor-pointer items-center gap-1.5">
                      <input type="checkbox" checked={showUtility} onChange={(e) => setShowUtility(e.target.checked)} className="accent-[#e0a243]" />
                      <span>Utility pops</span>
                    </label>
                  </div>

                  {/* Economy Buy-Type Winrates */}
                  {economySummary.length > 0 && (
                    <div className="rounded-md border border-slate-200 bg-slate-50 p-3 dark:border-[#1e2631] dark:bg-[#0d1117]">
                      <div className="mb-2 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
                        Economy Buy Win Rate
                      </div>
                      <div className="grid grid-cols-3 gap-2">
                        {economySummary.map((ec) => (
                          <div key={ec.buyType} className="rounded border border-slate-200 bg-white p-2 text-center dark:border-[#1e2631] dark:bg-[#11161d]">
                            <div className="text-[10px] font-semibold text-slate-500 dark:text-[#8b949e]">{ec.buyType}</div>
                            <div className="text-base font-bold tabular-nums text-amber-700 dark:text-[#e0a243]">{ec.winRate.toFixed(0)}%</div>
                            <div className="text-[9px] text-slate-400">{ec.wins}/{ec.rounds}</div>
                          </div>
                        ))}
                      </div>
                    </div>
                  )}

                  <div className="rounded-md border border-slate-200 bg-slate-50 p-3 dark:border-[#1e2631] dark:bg-[#0d1117]">
                    <div className="mb-2 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
                      Top Weapons
                    </div>
                    <div className="space-y-1.5">
                      {heatmap.topWeapons.map((w) => {
                        const pct = (w.kills / Math.max(heatmap.totalKills, 1)) * 100;
                        return (
                          <div key={w.weapon} className="text-[11px]">
                            <div className="mb-0.5 flex justify-between tabular-nums">
                              <span className="font-mono font-semibold text-slate-700 dark:text-[#e6edf3]">{w.weapon}</span>
                              <span className="text-slate-500 dark:text-[#8b949e]">{w.kills} ({pct.toFixed(0)}%)</span>
                            </div>
                            <div className="h-1 overflow-hidden rounded-full bg-slate-200 dark:bg-[#1e2631]">
                              <div className="h-full bg-[#e0a243]" style={{ width: `${Math.max(4, pct)}%` }} />
                            </div>
                          </div>
                        );
                      })}
                    </div>
                  </div>
                </>
              )}
            </div>
          </div>
        )}
      </section>

      {/* Visual Esport Insights (Zero Excel tables!) */}
      <div className="grid gap-4 lg:grid-cols-2">
        {aimStats.length > 0 && (
          <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
            <div className="mb-3 flex items-center justify-between">
              <h3 className="text-xs font-bold tracking-wider text-slate-700 uppercase dark:text-[#c9d1d9]">
                Aim &amp; Trade Discipline
              </h3>
              <span className="text-[10px] text-slate-400 dark:text-[#6e7681]">Counter-strafe &lt; 34 u/s</span>
            </div>
            <div className="space-y-3">
              {aimStats.slice(0, 6).map((a, idx) => (
                <div key={idx} className="space-y-1">
                  <div className="flex items-center justify-between text-xs">
                    <div className="flex items-center gap-2 min-w-0">
                      <span className="w-4 text-[10px] font-bold text-slate-400 tabular-nums">#{idx + 1}</span>
                      <span className="truncate font-semibold text-slate-900 dark:text-white">{a.name}</span>
                      <span className="text-[10px] text-slate-400 tabular-nums">{a.shots} shots</span>
                    </div>
                    <div className="flex items-center gap-2.5 tabular-nums">
                      {a.scopedPct !== null && (
                        <span className="text-[10px] text-slate-500 dark:text-[#8b949e]">
                          Scope {a.scopedPct.toFixed(0)}%
                        </span>
                      )}
                      <span className="text-[10px] text-emerald-700 dark:text-[#3fb950]">
                        TD {a.tradedDeathPct.toFixed(0)}%
                      </span>
                      <span className="w-11 text-right font-bold text-amber-700 dark:text-[#e0a243]">
                        {a.counterStrafePct.toFixed(0)}%
                      </span>
                    </div>
                  </div>
                  <div className="h-1.5 w-full overflow-hidden rounded-full bg-slate-100 dark:bg-[#1a222d]">
                    <div
                      className="h-full rounded-full bg-[#e0a243] transition-all"
                      style={{ width: `${Math.max(4, Math.min(100, a.counterStrafePct))}%` }}
                    />
                  </div>
                </div>
              ))}
            </div>
          </section>
        )}

        {flashStats.length > 0 && (
          <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
            <div className="mb-3 flex items-center justify-between">
              <h3 className="text-xs font-bold tracking-wider text-slate-700 uppercase dark:text-[#c9d1d9]">
                Flashbang Impact
              </h3>
              <div className="flex items-center gap-3 text-[10px]">
                <span className="inline-flex items-center gap-1 text-emerald-700 dark:text-[#3fb950]">
                  <span className="h-2 w-2 rounded-sm bg-[#3fb950]" /> Enemy
                </span>
                <span className="inline-flex items-center gap-1 text-rose-600 dark:text-[#f85149]">
                  <span className="h-2 w-2 rounded-sm bg-[#f85149]" /> Team
                </span>
              </div>
            </div>
            {(() => {
              const maxBlind = Math.max(1, ...flashStats.slice(0, 6).map((f) => Math.max(f.enemyBlindSec, f.teamBlindSec)));
              return (
                <div className="space-y-3">
                  {flashStats.slice(0, 6).map((f, idx) => (
                    <div key={idx} className="space-y-1">
                      <div className="flex items-center justify-between text-xs">
                        <span className="truncate font-semibold text-slate-900 dark:text-white">{f.name}</span>
                        <div className="flex items-center gap-3 tabular-nums text-[11px]">
                          <span className="font-semibold text-emerald-700 dark:text-[#3fb950]">
                            +{f.enemyBlindSec.toFixed(1)}s
                          </span>
                          <span className={f.teamBlindSec >= 3 ? "font-semibold text-rose-600 dark:text-[#f85149]" : "text-slate-400"}>
                            -{f.teamBlindSec.toFixed(1)}s
                          </span>
                        </div>
                      </div>
                      <div className="grid grid-cols-2 gap-1.5">
                        <div className="flex h-1.5 justify-end overflow-hidden rounded-full bg-slate-100 dark:bg-[#1a222d]">
                          <div
                            className="h-full rounded-full bg-[#3fb950]"
                            style={{ width: `${Math.max(f.enemyBlindSec > 0 ? 4 : 0, (f.enemyBlindSec / maxBlind) * 100)}%` }}
                          />
                        </div>
                        <div className="flex h-1.5 justify-start overflow-hidden rounded-full bg-slate-100 dark:bg-[#1a222d]">
                          <div
                            className="h-full rounded-full bg-[#f85149]"
                            style={{ width: `${Math.max(f.teamBlindSec > 0 ? 4 : 0, (f.teamBlindSec / maxBlind) * 100)}%` }}
                          />
                        </div>
                      </div>
                    </div>
                  ))}
                </div>
              );
            })()}
          </section>
        )}

        {topDuels.length > 0 && (
          <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
            <h3 className="mb-3 text-xs font-bold tracking-wider text-slate-700 uppercase dark:text-[#c9d1d9]">
              Top Rivalries
            </h3>
            <div className="grid gap-2 sm:grid-cols-2">
              {topDuels.slice(0, 6).map((d, idx) => (
                <div
                  key={idx}
                  className="flex items-center justify-between gap-2 rounded-md border border-slate-200 bg-slate-50 px-3 py-2.5 dark:border-[#1e2631] dark:bg-[#0d1117]"
                >
                  <div className="min-w-0 flex-1">
                    <div className="truncate text-xs font-bold text-slate-900 dark:text-white">
                      {d.attackerName}
                    </div>
                    <div className="truncate text-[10px] text-slate-500 dark:text-[#8b949e]">
                      dominated {d.victimName}
                    </div>
                  </div>
                  <div className="text-right shrink-0">
                    <div className="text-base font-black tabular-nums leading-none text-amber-700 dark:text-[#e0a243]">
                      {d.kills}
                    </div>
                    <div className="text-[9px] text-slate-400 tabular-nums">
                      {d.headshots} HS
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </section>
        )}

        {clutchSummary.length > 0 && (
          <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
            <h3 className="mb-3 text-xs font-bold tracking-wider text-slate-700 uppercase dark:text-[#c9d1d9]">
              Clutch Situations
            </h3>
            <div className="grid gap-2 sm:grid-cols-2">
              {clutchSummary.slice(0, 6).map((c, idx) => (
                <div
                  key={idx}
                  className="rounded-md border border-slate-200 bg-slate-50 p-3 dark:border-[#1e2631] dark:bg-[#0d1117]"
                >
                  <div className="mb-2 flex items-center justify-between gap-2">
                    <span className="truncate text-xs font-bold text-slate-900 dark:text-white">
                      {c.name}
                    </span>
                    <span
                      className={`rounded px-1.5 py-0.5 text-[10px] font-bold tabular-nums ${
                        c.totalWon > 0
                          ? "bg-[#3fb950]/15 text-emerald-700 dark:text-[#3fb950]"
                          : "bg-slate-200 text-slate-500 dark:bg-[#1f2630] dark:text-[#8b949e]"
                      }`}
                    >
                      {c.totalWon}/{c.totalAttempts}
                    </span>
                  </div>
                  <div className="grid grid-cols-3 gap-1.5 text-center text-[10px] tabular-nums">
                    {[
                      ["1v1", c.v1],
                      ["1v2", c.v2],
                      ["1v3+", c.v3p]
                    ].map(([lbl, val]) => (
                      <div key={lbl} className="rounded bg-white py-1 dark:bg-[#11161d]">
                        <div className="text-[9px] text-slate-400">{lbl}</div>
                        <div className="font-semibold text-slate-800 dark:text-[#e6edf3]">{val}</div>
                      </div>
                    ))}
                  </div>
                </div>
              ))}
            </div>
          </section>
        )}
      </div>
    </div>
  );
}
