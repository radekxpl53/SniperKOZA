import { useMemo, useRef, useState, type PointerEvent } from "react";
import type { ResearchPcaCentroid, ResearchPcaPoint } from "../../types/matches";

type ProjectionMode = "pc1-pc2" | "pc1-pc3" | "pc2-pc3" | "3d";

interface PcaScatterChartProps {
  points: ResearchPcaPoint[];
  centroids: ResearchPcaCentroid[];
  evr: number[];
}

const CLUSTER_COLORS = [
  "#6366f1",
  "#06b6d4",
  "#10b981",
  "#f59e0b",
  "#ec4899",
  "#8b5cf6",
  "#ef4444",
  "#14b8a6",
  "#3b82f6",
  "#84cc16"
];

function projectPoint(
  p: { pc1: number; pc2: number; pc3: number },
  mode: ProjectionMode,
  yawDeg: number,
  pitchDeg: number
): { x: number; y: number; depth: number } {
  if (mode === "pc1-pc2") return { x: p.pc1, y: p.pc2, depth: 0 };
  if (mode === "pc1-pc3") return { x: p.pc1, y: p.pc3, depth: 0 };
  if (mode === "pc2-pc3") return { x: p.pc2, y: p.pc3, depth: 0 };

  const yaw = (yawDeg * Math.PI) / 180;
  const pitch = (pitchDeg * Math.PI) / 180;

  const x1 = p.pc1 * Math.cos(yaw) - p.pc3 * Math.sin(yaw);
  const z1 = p.pc1 * Math.sin(yaw) + p.pc3 * Math.cos(yaw);
  const y2 = p.pc2 * Math.cos(pitch) - z1 * Math.sin(pitch);
  const z2 = p.pc2 * Math.sin(pitch) + z1 * Math.cos(pitch);

  const scale = 1 / (1 + z2 * 0.045);
  return { x: x1 * scale, y: y2 * scale, depth: z2 };
}

export function PcaScatterChart({ points, centroids, evr }: PcaScatterChartProps) {
  const [mode, setMode] = useState<ProjectionMode>("pc1-pc2");
  const [yaw, setYaw] = useState(32);
  const [pitch, setPitch] = useState(18);
  const [activeCluster, setActiveCluster] = useState<number | null>(null);
  const [hovered, setHovered] = useState<ResearchPcaPoint | null>(null);
  const dragRef = useRef<{ x: number; y: number; yaw: number; pitch: number } | null>(null);

  const width = 760;
  const height = 430;
  const pad = 48;

  const computed = useMemo(() => {
    const projectedPoints = points.map((pt) => ({
      raw: pt,
      ...projectPoint(pt, mode, yaw, pitch)
    }));
    const projectedCentroids = centroids.map((c) => ({
      raw: c,
      ...projectPoint(c, mode, yaw, pitch)
    }));

    const allX = [...projectedPoints.map((p) => p.x), ...projectedCentroids.map((c) => c.x)];
    const allY = [...projectedPoints.map((p) => p.y), ...projectedCentroids.map((c) => c.y)];

    const minX = allX.length ? Math.min(...allX) : -3;
    const maxX = allX.length ? Math.max(...allX) : 3;
    const minY = allY.length ? Math.min(...allY) : -3;
    const maxY = allY.length ? Math.max(...allY) : 3;

    const spanX = Math.max(maxX - minX, 1e-3);
    const spanY = Math.max(maxY - minY, 1e-3);

    const mapX = (x: number) => pad + ((x - minX) / spanX) * (width - pad * 2);
    const mapY = (y: number) => height - pad - ((y - minY) / spanY) * (height - pad * 2);

    const sortedPoints =
      mode === "3d" ? [...projectedPoints].sort((a, b) => a.depth - b.depth) : projectedPoints;

    return { sortedPoints, projectedCentroids, mapX, mapY, minX, maxX, minY, maxY };
  }, [points, centroids, mode, yaw, pitch]);

  const axisLabels: Record<ProjectionMode, [string, string]> = {
    "pc1-pc2": [
      `PC1 (${((evr[0] ?? 0) * 100).toFixed(1)}%)`,
      `PC2 (${((evr[1] ?? 0) * 100).toFixed(1)}%)`
    ],
    "pc1-pc3": [
      `PC1 (${((evr[0] ?? 0) * 100).toFixed(1)}%)`,
      `PC3 (${((evr[2] ?? 0) * 100).toFixed(1)}%)`
    ],
    "pc2-pc3": [
      `PC2 (${((evr[1] ?? 0) * 100).toFixed(1)}%)`,
      `PC3 (${((evr[2] ?? 0) * 100).toFixed(1)}%)`
    ],
    "3d": [
      `3D Orbit (EVR ${(((evr[0] ?? 0) + (evr[1] ?? 0) + (evr[2] ?? 0)) * 100).toFixed(1)}%)`,
      "Drag to rotate"
    ]
  };

  const handlePointerDown = (e: PointerEvent<SVGSVGElement>) => {
    if (mode !== "3d") return;
    dragRef.current = { x: e.clientX, y: e.clientY, yaw, pitch };
    e.currentTarget.setPointerCapture(e.pointerId);
  };

  const handlePointerMove = (e: PointerEvent<SVGSVGElement>) => {
    if (!dragRef.current || mode !== "3d") return;
    const dx = e.clientX - dragRef.current.x;
    const dy = e.clientY - dragRef.current.y;
    setYaw(dragRef.current.yaw + dx * 0.45);
    setPitch(Math.max(-80, Math.min(80, dragRef.current.pitch + dy * 0.45)));
  };

  const handlePointerUp = () => {
    dragRef.current = null;
  };

  const centroidByCluster = useMemo(() => {
    const map = new Map<number, ResearchPcaCentroid>();
    centroids.forEach((c) => map.set(c.cluster, c));
    return map;
  }, [centroids]);

  const ticks = [0, 0.25, 0.5, 0.75, 1];

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="inline-flex rounded-xl border border-slate-200 bg-slate-100/80 p-1 dark:border-slate-700 dark:bg-slate-800/80">
          {(["pc1-pc2", "pc1-pc3", "pc2-pc3", "3d"] as ProjectionMode[]).map((item) => (
            <button
              key={item}
              type="button"
              onClick={() => setMode(item)}
              className={`rounded-lg px-3 py-1.5 text-xs font-semibold uppercase tracking-wide transition ${
                mode === item
                  ? "bg-white text-indigo-600 shadow-sm dark:bg-slate-900 dark:text-indigo-300"
                  : "text-slate-600 hover:text-slate-900 dark:text-slate-300 dark:hover:text-white"
              }`}
            >
              {item === "3d" ? "3D Orbit" : item.replace("-", " / ")}
            </button>
          ))}
        </div>

        {mode === "3d" && (
          <div className="flex flex-wrap items-center gap-4 text-xs text-slate-600 dark:text-slate-300">
            <label className="flex items-center gap-2">
              <span>Yaw</span>
              <input
                type="range"
                min={-180}
                max={180}
                value={Math.round(yaw)}
                onChange={(e) => setYaw(Number(e.target.value))}
                className="w-24 accent-indigo-600"
              />
            </label>
            <label className="flex items-center gap-2">
              <span>Pitch</span>
              <input
                type="range"
                min={-80}
                max={80}
                value={Math.round(pitch)}
                onChange={(e) => setPitch(Number(e.target.value))}
                className="w-24 accent-indigo-600"
              />
            </label>
          </div>
        )}
      </div>

      <div className="relative overflow-hidden rounded-2xl border border-slate-200 bg-gradient-to-br from-white via-slate-50 to-indigo-50/40 dark:border-slate-800 dark:from-slate-900 dark:via-slate-900 dark:to-indigo-950/30">
        <svg
          viewBox={`0 0 ${width} ${height}`}
          className={`w-full select-none ${mode === "3d" ? "cursor-grab active:cursor-grabbing" : ""}`}
          onPointerDown={handlePointerDown}
          onPointerMove={handlePointerMove}
          onPointerUp={handlePointerUp}
          onPointerCancel={handlePointerUp}
          role="img"
          aria-label="PCA clustering projection"
        >
          {ticks.map((t) => {
            const x = pad + t * (width - pad * 2);
            const y = pad + t * (height - pad * 2);
            const valX = computed.minX + t * (computed.maxX - computed.minX);
            const valY = computed.maxY - t * (computed.maxY - computed.minY);
            return (
              <g key={t}>
                <line
                  x1={x}
                  y1={pad}
                  x2={x}
                  y2={height - pad}
                  className="stroke-slate-200/80 dark:stroke-slate-800"
                  strokeDasharray="3 4"
                />
                <line
                  x1={pad}
                  y1={y}
                  x2={width - pad}
                  y2={y}
                  className="stroke-slate-200/80 dark:stroke-slate-800"
                  strokeDasharray="3 4"
                />
                {mode !== "3d" && (
                  <>
                    <text
                      x={x}
                      y={height - pad + 18}
                      textAnchor="middle"
                      className="fill-slate-400 text-[10px] dark:fill-slate-500"
                    >
                      {valX.toFixed(1)}
                    </text>
                    <text
                      x={pad - 10}
                      y={y + 3}
                      textAnchor="end"
                      className="fill-slate-400 text-[10px] dark:fill-slate-500"
                    >
                      {valY.toFixed(1)}
                    </text>
                  </>
                )}
              </g>
            );
          })}

          <text
            x={width / 2}
            y={height - 10}
            textAnchor="middle"
            className="fill-slate-600 text-xs font-semibold dark:fill-slate-300"
          >
            {axisLabels[mode][0]}
          </text>
          <text
            x={16}
            y={height / 2}
            textAnchor="middle"
            transform={`rotate(-90 16 ${height / 2})`}
            className="fill-slate-600 text-xs font-semibold dark:fill-slate-300"
          >
            {axisLabels[mode][1]}
          </text>

          {computed.sortedPoints.map((item, idx) => {
            const color = CLUSTER_COLORS[item.raw.cluster % CLUSTER_COLORS.length];
            const dimmed = activeCluster !== null && activeCluster !== item.raw.cluster;
            const radius = mode === "3d" ? Math.max(2.0, 3.6 - item.depth * 0.14) : 3.2;
            const opacity = dimmed ? 0.08 : Math.max(0.28, Math.min(0.85, item.raw.maxMem));
            return (
              <circle
                key={idx}
                cx={computed.mapX(item.x)}
                cy={computed.mapY(item.y)}
                r={hovered === item.raw ? radius + 2.5 : radius}
                fill={color}
                fillOpacity={opacity}
                stroke={hovered === item.raw ? "#0f172a" : "none"}
                strokeWidth="1.2"
                onMouseEnter={() => setHovered(item.raw)}
                onMouseLeave={() => setHovered(null)}
                className="transition-opacity duration-200"
              />
            );
          })}

          {computed.projectedCentroids.map((c) => {
            const cx = computed.mapX(c.x);
            const cy = computed.mapY(c.y);
            const color = CLUSTER_COLORS[c.raw.cluster % CLUSTER_COLORS.length];
            const dimmed = activeCluster !== null && activeCluster !== c.raw.cluster;
            return (
              <g
                key={`c-${c.raw.cluster}`}
                opacity={dimmed ? 0.25 : 1}
                className="pointer-events-none"
              >
                <circle cx={cx} cy={cy} r={10} fill={color} fillOpacity="0.22" />
                <circle
                  cx={cx}
                  cy={cy}
                  r={7}
                  fill="#0f172a"
                  className="dark:fill-white"
                  fillOpacity="0.88"
                />
                <path
                  d={`M ${cx - 3.6} ${cy - 3.6} L ${cx + 3.6} ${cy + 3.6} M ${cx + 3.6} ${cy - 3.6} L ${cx - 3.6} ${cy + 3.6}`}
                  stroke={color}
                  strokeWidth="2.2"
                  strokeLinecap="round"
                />
              </g>
            );
          })}
        </svg>

        {hovered && (
          <div className="pointer-events-none absolute top-3 right-3 rounded-xl border border-slate-200 bg-white/95 px-3 py-2 text-xs shadow-lg backdrop-blur dark:border-slate-700 dark:bg-slate-900/95">
            <div className="font-semibold text-slate-900 dark:text-white">
              C{hovered.cluster}: {centroidByCluster.get(hovered.cluster)?.roleName ?? "Cluster"}
            </div>
            <div className="mt-1 grid grid-cols-2 gap-x-4 gap-y-0.5 text-slate-600 dark:text-slate-300">
              <span>PC1: {hovered.pc1.toFixed(2)}</span>
              <span>PC2: {hovered.pc2.toFixed(2)}</span>
              <span>PC3: {hovered.pc3.toFixed(2)}</span>
              <span>Max mem: {(hovered.maxMem * 100).toFixed(1)}%</span>
              <span className="col-span-2 text-slate-400">Source: {hovered.source}</span>
            </div>
          </div>
        )}
      </div>

      <div className="flex flex-wrap gap-2">
        <button
          type="button"
          onClick={() => setActiveCluster(null)}
          className={`rounded-full border px-3 py-1 text-xs font-medium transition ${
            activeCluster === null
              ? "border-indigo-500 bg-indigo-50 text-indigo-700 dark:bg-indigo-950/70 dark:text-indigo-200"
              : "border-slate-200 text-slate-600 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
          }`}
        >
          All ({points.length})
        </button>
        {centroids.map((c) => {
          const color = CLUSTER_COLORS[c.cluster % CLUSTER_COLORS.length];
          const isSelected = activeCluster === c.cluster;
          return (
            <button
              key={c.cluster}
              type="button"
              onClick={() => setActiveCluster(isSelected ? null : c.cluster)}
              className={`inline-flex items-center gap-2 rounded-full border px-3 py-1 text-xs font-medium transition ${
                isSelected
                  ? "border-slate-900 bg-slate-900 text-white dark:border-white dark:bg-white dark:text-slate-900"
                  : "border-slate-200 bg-white text-slate-700 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200 dark:hover:bg-slate-800"
              }`}
            >
              <span className="h-2.5 w-2.5 rounded-full" style={{ backgroundColor: color }} />
              <span>
                C{c.cluster} {c.roleName}
              </span>
              <span className="opacity-65">({c.count})</span>
            </button>
          );
        })}
      </div>
    </div>
  );
}
