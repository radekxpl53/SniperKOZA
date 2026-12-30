import { useMemo, useState } from "react";

interface FcmRadarChartProps {
  memberships: Record<string, number>;
  accentColor?: string;
}

function shortenLabel(label: string): string {
  const parts: Record<string, string> = {
    "Star Carry / Hard Entry": "Star Entry",
    "Opening / Space-Creator": "Opening",
    "Flash Support": "Flash Supp",
    "Utility Specialist": "Utility",
    "Passive Anchor / Trader": "Anchor",
    "Clutch Closer": "Clutch",
    "Aim-only / Eco-Pistol": "Aim / Eco",
    "Low-Impact / Struggling": "Low Impact"
  };
  return parts[label] ?? label;
}

export function FcmRadarChart({ memberships, accentColor = "#e0a243" }: FcmRadarChartProps) {
  const [hoveredKey, setHoveredKey] = useState<string | null>(null);

  const entries = useMemo(
    () =>
      Object.entries(memberships).map(([label, raw]) => ({
        label,
        short: shortenLabel(label),
        value: Math.max(0, Math.min(1, Number.isFinite(raw) ? raw : 0))
      })),
    [memberships]
  );

  if (entries.length < 3) {
    return (
      <div className="flex h-64 items-center justify-center rounded-xl border border-dashed border-slate-300 text-sm text-slate-500 dark:border-slate-700 dark:text-slate-400">
        No FCM membership vector yet. Click &ldquo;Recompute FCM&rdquo; to calculate roles.
      </div>
    );
  }

  const size = 360;
  const center = size / 2;
  const maxRadius = 118;
  const levels = [0.25, 0.5, 0.75, 1.0];
  const stepAngle = (Math.PI * 2) / entries.length;

  const pointAt = (index: number, ratio: number) => {
    const angle = -Math.PI / 2 + index * stepAngle;
    return {
      x: center + Math.cos(angle) * maxRadius * ratio,
      y: center + Math.sin(angle) * maxRadius * ratio
    };
  };

  const polygonPoints = entries
    .map((item, idx) => {
      const pt = pointAt(idx, Math.max(item.value, 0.02));
      return `${pt.x.toFixed(1)},${pt.y.toFixed(1)}`;
    })
    .join(" ");

  const hoveredItem = entries.find((e) => e.label === hoveredKey) ?? null;

  return (
    <div className="relative flex flex-col items-center">
      <svg
        viewBox={`0 0 ${size} ${size}`}
        className="w-full max-w-[360px] overflow-visible select-none"
        role="img"
        aria-label="FCM role membership radar chart"
      >
        <defs>
          <radialGradient id="fcmRadarFill" cx="50%" cy="50%" r="50%">
            <stop offset="0%" stopColor={accentColor} stopOpacity="0.28" />
            <stop offset="100%" stopColor={accentColor} stopOpacity="0.08" />
          </radialGradient>
        </defs>

        {levels.map((lvl) => {
          const pts = entries
            .map((_, idx) => {
              const p = pointAt(idx, lvl);
              return `${p.x.toFixed(1)},${p.y.toFixed(1)}`;
            })
            .join(" ");
          return (
            <polygon
              key={lvl}
              points={pts}
              fill="none"
              className="stroke-slate-200 dark:stroke-slate-700/80"
              strokeWidth={lvl === 1 ? 1.4 : 1}
              strokeDasharray={lvl === 1 ? undefined : "3 3"}
            />
          );
        })}

        {entries.map((item, idx) => {
          const outer = pointAt(idx, 1);
          const labelPt = pointAt(idx, 1.24);
          const anchor =
            labelPt.x < center - 18 ? "end" : labelPt.x > center + 18 ? "start" : "middle";

          return (
            <g key={item.label}>
              <line
                x1={center}
                y1={center}
                x2={outer.x}
                y2={outer.y}
                className="stroke-slate-200 dark:stroke-slate-700/70"
                strokeWidth="1"
              />
              <text
                x={labelPt.x}
                y={labelPt.y}
                textAnchor={anchor}
                dominantBaseline="middle"
                className={`text-[11px] font-medium transition-colors ${
                  hoveredKey === item.label
                    ? "fill-[#e0a243] font-semibold"
                    : "fill-slate-600 dark:fill-[#c9d1d9]"
                }`}
              >
                {item.short}
              </text>
              <text
                x={labelPt.x}
                y={labelPt.y + 13}
                textAnchor={anchor}
                dominantBaseline="middle"
                className="fill-slate-400 text-[10px] dark:fill-slate-500"
              >
                {(item.value * 100).toFixed(1)}%
              </text>
            </g>
          );
        })}

        <polygon
          points={polygonPoints}
          fill="url(#fcmRadarFill)"
          stroke={accentColor}
          strokeWidth="2"
          className="transition-all duration-300 ease-out"
        />

        {entries.map((item, idx) => {
          const pt = pointAt(idx, Math.max(item.value, 0.02));
          const isHovered = hoveredKey === item.label;
          return (
            <g
              key={`dot-${item.label}`}
              onMouseEnter={() => setHoveredKey(item.label)}
              onMouseLeave={() => setHoveredKey(null)}
              className="cursor-pointer"
            >
              <circle cx={pt.x} cy={pt.y} r="14" fill="transparent" />
              <circle
                cx={pt.x}
                cy={pt.y}
                r={isHovered ? 6 : 4}
                fill={accentColor}
                className="stroke-white transition-all duration-200 dark:stroke-slate-900"
                strokeWidth="2"
              />
            </g>
          );
        })}
      </svg>

      <div className="mt-1 flex min-h-7 items-center justify-center">
        {hoveredItem ? (
          <span className="rounded border border-[#e0a243]/35 bg-[#e0a243]/10 px-2.5 py-0.5 text-xs font-semibold text-[#e0a243]">
            {hoveredItem.label}: {(hoveredItem.value * 100).toFixed(2)}%
          </span>
        ) : (
          <span className="text-[11px] text-slate-400 dark:text-[#6e7681]">
            Hover points to inspect exact fuzzy membership
          </span>
        )}
      </div>
    </div>
  );
}
