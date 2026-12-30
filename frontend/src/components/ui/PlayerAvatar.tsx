import { useState } from "react";

const FALLBACK_COLORS = [
  "bg-[#2d3b4e] text-sky-200",
  "bg-[#3d3124] text-amber-200",
  "bg-[#263832] text-emerald-200",
  "bg-[#3b2a2f] text-rose-200",
  "bg-[#2f3342] text-slate-200",
  "bg-[#28363c] text-cyan-200"
];

function hashSteamId(steamId: string): number {
  let hash = 0;
  for (let i = 0; i < steamId.length; i++) {
    hash = (hash * 31 + steamId.charCodeAt(i)) >>> 0;
  }
  return hash;
}

export function resolvePlayerDisplayName(
  steamId64: string,
  personaName?: string | null
): { name: string; isSteamLive: boolean } {
  if (personaName && personaName.trim().length > 0) {
    return { name: personaName.trim(), isSteamLive: true };
  }
  const tail = steamId64.length >= 4 ? steamId64.slice(-4) : steamId64;
  return { name: `Player_${tail}`, isSteamLive: false };
}

interface PlayerAvatarProps {
  steamId64: string;
  personaName?: string | null;
  avatarUrl?: string | null;
  size?: "sm" | "md" | "lg";
  ringClassName?: string;
}

export function PlayerAvatar({
  steamId64,
  personaName,
  avatarUrl,
  size = "sm",
  ringClassName = ""
}: PlayerAvatarProps) {
  const [imgFailed, setImgFailed] = useState(false);
  const { name } = resolvePlayerDisplayName(steamId64, personaName);
  const colorClass = FALLBACK_COLORS[hashSteamId(steamId64) % FALLBACK_COLORS.length];
  const initials = personaName
    ? personaName
        .trim()
        .split(/\s+/)
        .slice(0, 2)
        .map((part) => part[0]?.toUpperCase() ?? "")
        .join("")
    : steamId64.slice(-2);

  const dims =
    size === "lg"
      ? "h-14 w-14 rounded-md text-lg"
      : size === "md"
        ? "h-10 w-10 rounded-md text-sm"
        : "h-7 w-7 rounded text-[10px]";

  if (avatarUrl && !imgFailed) {
    return (
      <img
        src={avatarUrl}
        alt={name}
        onError={() => setImgFailed(true)}
        className={`${dims} shrink-0 object-cover border border-slate-300 dark:border-white/10 ${ringClassName}`}
      />
    );
  }

  return (
    <div
      title={name}
      className={`${dims} flex shrink-0 items-center justify-center ${colorClass} font-bold border border-slate-300 dark:border-white/10 ${ringClassName}`}
    >
      {initials || "CS"}
    </div>
  );
}
