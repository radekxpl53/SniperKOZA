from collections import Counter, defaultdict
from pathlib import Path
import math

import pandas as pd
from demoparser2 import DemoParser

from app.parser.decompressor import prepare_dem_file, validate_demo_file

SAMPLE_DEMOS_DIR = Path(__file__).resolve().parent.parent.parent / "data" / "raw" / "igl_replays"
TRADE_WINDOW_TICKS = 320

# Oficjalne parametry radarow CS2 (pos_x, pos_y, scale dla obrazow 1024x1024)
MAP_RADAR_META: dict[str, dict[str, float]] = {
    "de_mirage": {"pos_x": -3230.0, "pos_y": 1713.0, "scale": 5.0},
    "de_inferno": {"pos_x": -2087.0, "pos_y": 3870.0, "scale": 4.9},
    "de_dust2": {"pos_x": -2476.0, "pos_y": 3239.0, "scale": 4.4},
    "de_anubis": {"pos_x": -2796.0, "pos_y": 3328.0, "scale": 5.22},
    "de_ancient": {"pos_x": -2953.0, "pos_y": 2164.0, "scale": 5.0},
    "de_nuke": {"pos_x": -3453.0, "pos_y": 2887.0, "scale": 7.0, "lower_z": -495.0},
    "de_vertigo": {"pos_x": -3168.0, "pos_y": 1762.0, "scale": 4.0, "lower_z": 11700.0},
    "de_overpass": {"pos_x": -4831.0, "pos_y": 1781.0, "scale": 5.2},
}

RIFLE_PISTOL_WEAPONS = {
    "ak47", "m4a1", "m4a1_silencer", "aug", "sg556", "famas", "galilar",
    "glock", "usp_silencer", "hkp2000", "p250", "fiveseven", "tec9", "cz75a", "deagle", "elite",
    "awp", "ssg08", "scar20", "g3sg1",
}


def world_to_radar(world_x: float, world_y: float, map_name: str) -> tuple[float, float] | None:
    meta = MAP_RADAR_META.get(map_name.lower())
    if meta is None:
        return None
    nx = (world_x - meta["pos_x"]) / (meta["scale"] * 1024.0)
    ny = (meta["pos_y"] - world_y) / (meta["scale"] * 1024.0)
    return (round(max(0.0, min(1.0, nx)), 4), round(max(0.0, min(1.0, ny)), 4))


def radar_level_for_z(map_name: str, z_val: object) -> str:
    meta = MAP_RADAR_META.get(map_name.lower())
    if meta is None or "lower_z" not in meta or _is_nan(z_val):
        return "upper"
    return "lower" if float(z_val) < meta["lower_z"] else "upper"


def list_sample_demos(base_dir: Path = SAMPLE_DEMOS_DIR) -> list[dict[str, object]]:
    if not base_dir.exists():
        return []
    items: list[dict[str, object]] = []
    for path in sorted(base_dir.glob("*.dem")):
        try:
            parser = DemoParser(str(path))
            header = parser.parse_header() or {}
            map_name = str(header.get("map_name") or "unknown").strip()
            items.append(
                {
                    "fileName": path.name,
                    "mapName": map_name,
                    "sizeMb": round(path.stat().st_size / (1024 * 1024), 1),
                    "hasRadar": map_name.lower() in MAP_RADAR_META,
                    "hasLowerRadar": "lower_z" in MAP_RADAR_META.get(map_name.lower(), {}),
                }
            )
        except Exception:
            continue
    return items


def _safe_event(parser: DemoParser, name: str, **kwargs) -> pd.DataFrame:
    try:
        df = parser.parse_event(name, **kwargs)
        return df if df is not None else pd.DataFrame()
    except Exception:
        return pd.DataFrame()


def _is_nan(v: object) -> bool:
    return v is None or (isinstance(v, float) and math.isnan(v))


def _normalize_side(val: object) -> str:
    if isinstance(val, str):
        upper = val.strip().upper()
        if upper in ("CT", "T"):
            return upper
    if val == 3 or val == 3.0:
        return "CT"
    if val == 2 or val == 2.0:
        return "T"
    return "UNK"


def _classify_buy(equip_value: float) -> str:
    if equip_value < 9000:
        return "Eco"
    if equip_value < 19000:
        return "Force"
    return "Full Buy"


def extract_heatmap_from_demo(raw_file_path: str) -> dict[str, object]:
    source_path = validate_demo_file(raw_file_path)
    dem_path, should_cleanup = prepare_dem_file(source_path)
    try:
        parser = DemoParser(str(dem_path))
        header = parser.parse_header() or {}
        map_name = str(header.get("map_name") or "unknown").strip().lower()

        deaths_df = _safe_event(
            parser,
            "player_death",
            player=["X", "Y", "Z", "team_num", "name"],
            other=["total_rounds_played", "is_warmup_period"],
        )
        blinds_df = _safe_event(
            parser,
            "player_blind",
            player=["team_num", "name"],
            other=["total_rounds_played", "is_warmup_period"],
        )
        round_ends_df = _safe_event(parser, "round_end")
        freeze_ends_df = _safe_event(parser, "round_freeze_end", other=["total_rounds_played"])
        weapon_fire_df = _safe_event(
            parser,
            "weapon_fire",
            player=["velocity_X", "velocity_Y", "is_scoped", "name"],
            other=["total_rounds_played", "is_warmup_period"],
        )

        economy_rows: list[dict[str, object]] = []
        if freeze_ends_df is not None and not freeze_ends_df.empty and "tick" in freeze_ends_df.columns:
            tick_to_round: dict[int, int] = {}
            for row in freeze_ends_df.to_dict(orient="records"):
                t_val = row.get("tick")
                r_val = row.get("total_rounds_played")
                if not _is_nan(t_val) and not _is_nan(r_val):
                    tick_to_round[int(t_val)] = int(r_val) + 1
            if tick_to_round:
                try:
                    econ_df = parser.parse_ticks(
                        ["current_equip_value", "balance", "team_num"],
                        ticks=sorted(tick_to_round.keys()),
                    )
                    if econ_df is not None and not econ_df.empty:
                        for t_val, grp in econ_df.groupby("tick"):
                            r_num = tick_to_round.get(int(t_val))
                            if not r_num:
                                continue
                            ct_grp = grp[grp["team_num"] == 3]
                            t_grp = grp[grp["team_num"] == 2]
                            ct_eq = float(ct_grp["current_equip_value"].fillna(0).sum()) if not ct_grp.empty else 0.0
                            t_eq = float(t_grp["current_equip_value"].fillna(0).sum()) if not t_grp.empty else 0.0
                            economy_rows.append(
                                {
                                    "round": r_num,
                                    "ctEquip": round(ct_eq),
                                    "tEquip": round(t_eq),
                                    "ctBuy": _classify_buy(ct_eq),
                                    "tBuy": _classify_buy(t_eq),
                                }
                            )
                except Exception:
                    economy_rows = []

        smokes_df = _safe_event(parser, "smokegrenade_detonate", other=["total_rounds_played", "is_warmup_period"])
        mollies_df = _safe_event(parser, "inferno_startburn", other=["total_rounds_played", "is_warmup_period"])
        he_df = _safe_event(parser, "hegrenade_detonate", other=["total_rounds_played", "is_warmup_period"])
        flashes_df = _safe_event(parser, "flashbang_detonate", other=["total_rounds_played", "is_warmup_period"])

        return build_heatmap_payload(
            map_name=map_name,
            deaths_df=deaths_df,
            source_name=source_path.name,
            blinds_df=blinds_df,
            round_ends_df=round_ends_df,
            utility_dfs={
                "smoke": smokes_df,
                "molotov": mollies_df,
                "he": he_df,
                "flash": flashes_df,
            },
            economy_rows=economy_rows,
            weapon_fire_df=weapon_fire_df,
        )
    finally:
        if should_cleanup:
            Path(dem_path).unlink(missing_ok=True)


def extract_round_replay(raw_file_path: str, round_num: int, stride: int = 24) -> dict[str, object]:
    """Extracts downsampled 2D player positions for a single selected round (mini-replay)."""
    source_path = validate_demo_file(raw_file_path)
    dem_path, should_cleanup = prepare_dem_file(source_path)
    try:
        parser = DemoParser(str(dem_path))
        header = parser.parse_header() or {}
        map_name = str(header.get("map_name") or "unknown").strip().lower()
        freeze_df = _safe_event(parser, "round_freeze_end", other=["total_rounds_played"])
        end_df = _safe_event(parser, "round_end")
        deaths_df = _safe_event(
            parser,
            "player_death",
            player=["X", "Y", "Z", "team_num", "name"],
            other=["total_rounds_played", "is_warmup_period"],
        )

        start_tick = None
        for row in freeze_df.to_dict(orient="records"):
            if not _is_nan(row.get("total_rounds_played")) and int(row["total_rounds_played"]) + 1 == round_num:
                start_tick = int(row["tick"])
                break

        end_tick = None
        for row in end_df.to_dict(orient="records"):
            if not _is_nan(row.get("round")) and int(row["round"]) == round_num:
                end_tick = int(row["tick"])
                break

        if start_tick is None or end_tick is None or end_tick <= start_tick:
            return {"round": round_num, "mapName": map_name, "frames": [], "kills": []}

        # Max ~180 frames per round to keep JSON light and playback snappy
        safe_stride = max(stride, (end_tick - start_tick) // 160)
        sample_ticks = list(range(start_tick, end_tick + 1, safe_stride))
        if sample_ticks[-1] != end_tick:
            sample_ticks.append(end_tick)

        ticks_df = parser.parse_ticks(
            ["X", "Y", "Z", "yaw", "health", "is_alive", "team_num"],
            ticks=sample_ticks,
        )

        frames: list[dict[str, object]] = []
        if ticks_df is not None and not ticks_df.empty:
            for t_val, grp in ticks_df.groupby("tick", sort=True):
                players_list = []
                for row in grp.to_dict(orient="records"):
                    px, py = row.get("X"), row.get("Y")
                    if _is_nan(px) or _is_nan(py):
                        continue
                    pos = world_to_radar(float(px), float(py), map_name)
                    if pos is None:
                        continue
                    players_list.append(
                        {
                            "name": str(row.get("name") or "")[:18],
                            "side": _normalize_side(row.get("team_num")),
                            "x": pos[0],
                            "y": pos[1],
                            "yaw": round(float(row.get("yaw") or 0.0), 1),
                            "hp": int(row.get("health") or 0),
                            "alive": bool(row.get("is_alive", False)),
                            "level": radar_level_for_z(map_name, row.get("Z")),
                        }
                    )
                frames.append(
                    {
                        "tick": int(t_val),
                        "sec": round((int(t_val) - start_tick) / 64.0, 1),
                        "players": players_list,
                    }
                )

        round_kills: list[dict[str, object]] = []
        if deaths_df is not None and not deaths_df.empty:
            for row in deaths_df.to_dict(orient="records"):
                if bool(row.get("is_warmup_period", False)):
                    continue
                if _is_nan(row.get("total_rounds_played")) or int(row["total_rounds_played"]) + 1 != round_num:
                    continue
                t_val = int(row.get("tick") or start_tick)
                vx, vy = row.get("user_X"), row.get("user_Y")
                v_pos = world_to_radar(float(vx), float(vy), map_name) if not (_is_nan(vx) or _is_nan(vy)) else None
                round_kills.append(
                    {
                        "tick": t_val,
                        "sec": round((t_val - start_tick) / 64.0, 1),
                        "attackerName": str(row.get("attacker_name") or "")[:18],
                        "victimName": str(row.get("user_name") or "")[:18],
                        "weapon": str(row.get("weapon") or ""),
                        "headshot": bool(row.get("headshot", False)),
                        "x": v_pos[0] if v_pos else 0.5,
                        "y": v_pos[1] if v_pos else 0.5,
                    }
                )

        return {
            "round": round_num,
            "mapName": map_name,
            "radarImageUrl": f"/radars/{map_name}.png" if map_name in MAP_RADAR_META else None,
            "lowerRadarImageUrl": f"/radars/{map_name}_lower.png" if "lower_z" in MAP_RADAR_META.get(map_name, {}) else None,
            "durationSec": round((end_tick - start_tick) / 64.0, 1),
            "frames": frames,
            "kills": round_kills,
        }
    finally:
        if should_cleanup:
            Path(dem_path).unlink(missing_ok=True)


def build_heatmap_payload(
    map_name: str,
    deaths_df: pd.DataFrame,
    source_name: str,
    blinds_df: pd.DataFrame | None = None,
    round_ends_df: pd.DataFrame | None = None,
    utility_dfs: dict[str, pd.DataFrame] | None = None,
    economy_rows: list[dict[str, object]] | None = None,
    weapon_fire_df: pd.DataFrame | None = None,
) -> dict[str, object]:
    kills: list[dict[str, object]] = []
    players_seen: dict[str, str] = {}
    player_sides: dict[str, str] = {}
    weapons_count: dict[str, int] = {}
    duel_counts: dict[tuple[str, str], dict[str, int]] = defaultdict(lambda: {"kills": 0, "headshots": 0})
    round_player_kills: dict[int, Counter[str]] = defaultdict(Counter)
    opening_seen_rounds: set[int] = set()
    death_total = Counter()
    traded_deaths = Counter()
    round_winners_map: dict[int, str] = {}

    if round_ends_df is not None and not round_ends_df.empty:
        for row in round_ends_df.to_dict(orient="records"):
            raw_r = row.get("round")
            if not _is_nan(raw_r):
                w = _normalize_side(row.get("winner"))
                if w in ("CT", "T"):
                    round_winners_map[int(raw_r)] = w

    # Clutch tier tracking (1v1 / 1v2 / 1v3+) per round
    clutch_tiers: dict[str, dict[str, int]] = defaultdict(
        lambda: {"a1v1": 0, "w1v1": 0, "a1v2": 0, "w1v2": 0, "a1v3p": 0, "w1v3p": 0}
    )

    if deaths_df is not None and not deaths_df.empty:
        ordered = deaths_df.sort_values("tick") if "tick" in deaths_df.columns else deaths_df
        records = ordered.to_dict(orient="records")

        # Pre-pass: group deaths by round for traded-deaths & clutch tier calc
        deaths_by_round: dict[int, list[dict[str, object]]] = defaultdict(list)

        for row in records:
            if bool(row.get("is_warmup_period", False)):
                continue

            ax, ay = row.get("attacker_X"), row.get("attacker_Y")
            vx, vy = row.get("user_X"), row.get("user_Y")
            if any(_is_nan(v) for v in (ax, ay, vx, vy)):
                continue

            a_pos = world_to_radar(float(ax), float(ay), map_name)
            v_pos = world_to_radar(float(vx), float(vy), map_name)
            if a_pos is None or v_pos is None:
                continue

            round_num = int(row.get("total_rounds_played") or 0) + 1
            a_sid = str(row.get("attacker_steamid") or "").strip()
            v_sid = str(row.get("user_steamid") or "").strip()
            a_name = str(row.get("attacker_name") or a_sid[-4:] or "Unknown").strip()
            v_name = str(row.get("user_name") or v_sid[-4:] or "Unknown").strip()
            a_side = _normalize_side(row.get("attacker_team_num"))
            v_side = _normalize_side(row.get("user_team_num"))
            if a_sid:
                players_seen[a_sid] = a_name
                if a_side in ("CT", "T"):
                    player_sides[a_sid] = a_side
            if v_sid:
                players_seen[v_sid] = v_name
                if v_side in ("CT", "T"):
                    player_sides[v_sid] = v_side

            weapon = str(row.get("weapon") or "unknown").strip()
            is_hs = bool(row.get("headshot", False))
            weapons_count[weapon] = weapons_count.get(weapon, 0) + 1
            is_opening = round_num not in opening_seen_rounds
            opening_seen_rounds.add(round_num)

            if a_sid and v_sid and a_sid != v_sid and (a_side != v_side or a_side == "UNK"):
                round_player_kills[round_num][a_sid] += 1
                duel = duel_counts[(a_sid, v_sid)]
                duel["kills"] += 1
                if is_hs:
                    duel["headshots"] += 1

            deaths_by_round[round_num].append(
                {
                    "tick": int(row.get("tick") or 0),
                    "attacker": a_sid,
                    "victim": v_sid,
                    "attackerSide": a_side,
                    "victimSide": v_side,
                }
            )

            kills.append(
                {
                    "round": round_num,
                    "attackerSteamId": a_sid,
                    "attackerName": a_name,
                    "attackerSide": a_side,
                    "attackerX": a_pos[0],
                    "attackerY": a_pos[1],
                    "victimSteamId": v_sid,
                    "victimName": v_name,
                    "victimSide": v_side,
                    "victimX": v_pos[0],
                    "victimY": v_pos[1],
                    "level": radar_level_for_z(map_name, row.get("user_Z")),
                    "weapon": weapon,
                    "headshot": is_hs,
                    "throughSmoke": bool(row.get("thrusmoke", False)),
                    "noScope": bool(row.get("noscope", False)),
                    "blind": bool(row.get("attackerblind", False)),
                    "wallbang": int(row.get("penetrated") or 0) > 0,
                    "assistedFlash": bool(row.get("assistedflash", False)),
                    "isOpening": is_opening,
                }
            )

        # Compute Traded Deaths % & Clutch Tiers (1v1 / 1v2 / 1v3+)
        for r_num, events in deaths_by_round.items():
            # Traded deaths
            for i, ev in enumerate(events):
                v_sid = str(ev["victim"])
                a_sid = str(ev["attacker"])
                if not v_sid:
                    continue
                death_total[v_sid] += 1
                for j in range(i + 1, len(events)):
                    if int(events[j]["tick"]) - int(ev["tick"]) > TRADE_WINDOW_TICKS:
                        break
                    if events[j]["victim"] == a_sid and events[j]["attackerSide"] == ev["victimSide"]:
                        traded_deaths[v_sid] += 1
                        break

            # Clutch tiers
            round_roster_ct = {sid for sid, sd in player_sides.items() if sd == "CT"}
            round_roster_t = {sid for sid, sd in player_sides.items() if sd == "T"}
            if len(round_roster_ct) != 5 or len(round_roster_t) != 5:
                continue
            dead_ct: set[str] = set()
            dead_t: set[str] = set()
            clutcher_seen: set[str] = set()
            winner = round_winners_map.get(r_num)
            for ev in events:
                v_sid = str(ev["victim"])
                if ev["victimSide"] == "CT":
                    dead_ct.add(v_sid)
                elif ev["victimSide"] == "T":
                    dead_t.add(v_sid)
                alive_ct = round_roster_ct - dead_ct
                alive_t = round_roster_t - dead_t
                if len(alive_ct) == 1 and len(alive_t) >= 1:
                    c_sid = next(iter(alive_ct))
                    if c_sid not in clutcher_seen:
                        clutcher_seen.add(c_sid)
                        bucket = "1v1" if len(alive_t) == 1 else "1v2" if len(alive_t) == 2 else "1v3p"
                        clutch_tiers[c_sid][f"a{bucket}"] += 1
                        if winner == "CT":
                            clutch_tiers[c_sid][f"w{bucket}"] += 1
                if len(alive_t) == 1 and len(alive_ct) >= 1:
                    c_sid = next(iter(alive_t))
                    if c_sid not in clutcher_seen:
                        clutcher_seen.add(c_sid)
                        bucket = "1v1" if len(alive_ct) == 1 else "1v2" if len(alive_ct) == 2 else "1v3p"
                        clutch_tiers[c_sid][f"a{bucket}"] += 1
                        if winner == "T":
                            clutch_tiers[c_sid][f"w{bucket}"] += 1

    # Round-by-round timeline + multi-kills (3K/4K/5K ACE) + economy merge
    econ_by_round = {int(e["round"]): e for e in (economy_rows or [])}
    buy_win_stats: dict[str, dict[str, int]] = defaultdict(lambda: {"rounds": 0, "wins": 0})
    round_timeline: list[dict[str, object]] = []
    if round_ends_df is not None and not round_ends_df.empty:
        seen_r: set[int] = set()
        for row in round_ends_df.to_dict(orient="records"):
            raw_r = row.get("round")
            if _is_nan(raw_r):
                continue
            r_num = int(raw_r)
            if r_num <= 0 or r_num in seen_r:
                continue
            seen_r.add(r_num)
            winner = _normalize_side(row.get("winner"))
            reason_raw = str(row.get("reason") or "elimination").lower()
            reason = (
                "bomb"
                if "target_bombed" in reason_raw or reason_raw == "1"
                else "defuse"
                if "defused" in reason_raw or reason_raw == "7"
                else "time"
                if "saved" in reason_raw or "time" in reason_raw or reason_raw == "12"
                else "elim"
            )
            mk = round_player_kills.get(r_num, Counter())
            multi_kills = [
                {"name": players_seen.get(sid, sid[-4:]), "kills": cnt}
                for sid, cnt in mk.items()
                if cnt >= 3
            ]
            multi_kills.sort(key=lambda x: int(x["kills"]), reverse=True)
            econ = econ_by_round.get(r_num)
            if econ and winner in ("CT", "T"):
                for side_key, buy_key in (("CT", "ctBuy"), ("T", "tBuy")):
                    tier = str(econ[buy_key])
                    buy_win_stats[tier]["rounds"] += 1
                    if winner == side_key:
                        buy_win_stats[tier]["wins"] += 1

            round_timeline.append(
                {
                    "round": r_num,
                    "winner": winner,
                    "reason": reason,
                    "multiKills": multi_kills,
                    "ctEquip": econ["ctEquip"] if econ else None,
                    "tEquip": econ["tEquip"] if econ else None,
                    "ctBuy": econ["ctBuy"] if econ else None,
                    "tBuy": econ["tBuy"] if econ else None,
                }
            )
        round_timeline.sort(key=lambda x: int(x["round"]))

    economy_summary = [
        {
            "buyType": tier,
            "rounds": st["rounds"],
            "wins": st["wins"],
            "winRate": round((st["wins"] / st["rounds"]) * 100, 1) if st["rounds"] > 0 else 0.0,
        }
        for tier in ("Eco", "Force", "Full Buy")
        for st in [buy_win_stats.get(tier, {"rounds": 0, "wins": 0})]
        if st["rounds"] > 0
    ]

    # Aim mechanics: Counter-Strafe % (< 34 u/s on rifle/pistol/sniper shots) + Scoped %
    aim_agg: dict[str, dict[str, int]] = defaultdict(lambda: {"shots": 0, "stillShots": 0, "sniperShots": 0, "scopedShots": 0})
    if weapon_fire_df is not None and not weapon_fire_df.empty:
        for row in weapon_fire_df.to_dict(orient="records"):
            if bool(row.get("is_warmup_period", False)):
                continue
            sid = str(row.get("user_steamid") or "").strip()
            if not sid:
                continue
            wep = str(row.get("weapon") or "").strip().lower().removeprefix("weapon_")
            if wep not in RIFLE_PISTOL_WEAPONS:
                continue
            vx, vy = row.get("user_velocity_X"), row.get("user_velocity_Y")
            if _is_nan(vx) or _is_nan(vy):
                continue
            speed = math.hypot(float(vx), float(vy))
            st = aim_agg[sid]
            st["shots"] += 1
            if speed < 34.0:
                st["stillShots"] += 1
            if wep in ("awp", "ssg08", "scar20", "g3sg1"):
                st["sniperShots"] += 1
                if bool(row.get("user_is_scoped", False)):
                    st["scopedShots"] += 1
            name = str(row.get("user_name") or "").strip()
            if name and sid not in players_seen:
                players_seen[sid] = name

    aim_stats = [
        {
            "name": players_seen.get(sid, sid[-4:]),
            "shots": st["shots"],
            "counterStrafePct": round((st["stillShots"] / max(st["shots"], 1)) * 100, 1),
            "scopedPct": round((st["scopedShots"] / st["sniperShots"]) * 100, 1) if st["sniperShots"] >= 3 else None,
            "tradedDeathPct": round((traded_deaths[sid] / max(death_total[sid], 1)) * 100, 1) if death_total[sid] > 0 else 0.0,
        }
        for sid, st in aim_agg.items()
        if st["shots"] >= 10
    ]
    aim_stats.sort(key=lambda x: float(x["counterStrafePct"]), reverse=True)

    # Clutch breakdown list
    clutch_summary = [
        {
            "name": players_seen.get(sid, sid[-4:]),
            "v1": f"{st['w1v1']}/{st['a1v1']}",
            "v2": f"{st['w1v2']}/{st['a1v2']}",
            "v3p": f"{st['w1v3p']}/{st['a1v3p']}",
            "totalWon": st["w1v1"] + st["w1v2"] + st["w1v3p"],
            "totalAttempts": st["a1v1"] + st["a1v2"] + st["a1v3p"],
        }
        for sid, st in clutch_tiers.items()
        if (st["a1v1"] + st["a1v2"] + st["a1v3p"]) > 0
    ]
    clutch_summary.sort(key=lambda x: (int(x["totalWon"]), int(x["totalAttempts"])), reverse=True)

    # Flash efficiency & Team-Flash Shame Board (player_blind)
    flash_agg: dict[str, dict[str, float]] = defaultdict(
        lambda: {"enemyBlindSec": 0.0, "enemyCount": 0.0, "teamBlindSec": 0.0, "teamCount": 0.0}
    )
    if blinds_df is not None and not blinds_df.empty:
        for row in blinds_df.to_dict(orient="records"):
            if bool(row.get("is_warmup_period", False)):
                continue
            a_sid = str(row.get("attacker_steamid") or "").strip()
            v_sid = str(row.get("user_steamid") or "").strip()
            dur = row.get("blind_duration")
            if not a_sid or not v_sid or a_sid == v_sid or _is_nan(dur):
                continue
            dur_f = float(dur)
            if dur_f < 0.25:
                continue
            a_name = str(row.get("attacker_name") or "").strip()
            if a_name and a_sid not in players_seen:
                players_seen[a_sid] = a_name
            a_side = _normalize_side(row.get("attacker_team_num"))
            v_side = _normalize_side(row.get("user_team_num"))
            if a_side == "UNK":
                a_side = player_sides.get(a_sid, "UNK")
            if v_side == "UNK":
                v_side = player_sides.get(v_sid, "UNK")

            entry = flash_agg[a_sid]
            if a_side in ("CT", "T") and v_side in ("CT", "T") and a_side == v_side:
                entry["teamBlindSec"] += dur_f
                entry["teamCount"] += 1
            else:
                entry["enemyBlindSec"] += dur_f
                entry["enemyCount"] += 1

    flash_stats = [
        {
            "name": players_seen.get(sid, sid[-4:]),
            "enemyBlindSec": round(st["enemyBlindSec"], 1),
            "enemyCount": int(st["enemyCount"]),
            "teamBlindSec": round(st["teamBlindSec"], 1),
            "teamCount": int(st["teamCount"]),
        }
        for sid, st in flash_agg.items()
    ]
    flash_stats.sort(key=lambda x: float(x["enemyBlindSec"]), reverse=True)

    utility_events: list[dict[str, object]] = []
    if utility_dfs:
        for util_type, udf in utility_dfs.items():
            if udf is None or udf.empty:
                continue
            for row in udf.to_dict(orient="records"):
                if bool(row.get("is_warmup_period", False)):
                    continue
                ux, uy = row.get("x"), row.get("y")
                if _is_nan(ux) or _is_nan(uy):
                    continue
                pos = world_to_radar(float(ux), float(uy), map_name)
                if pos is None:
                    continue
                utility_events.append(
                    {
                        "type": util_type,
                        "round": int(row.get("total_rounds_played") or 0) + 1,
                        "x": pos[0],
                        "y": pos[1],
                        "level": radar_level_for_z(map_name, row.get("z")),
                    }
                )

    top_duels = [
        {
            "attackerName": players_seen.get(a, a[-4:]),
            "victimName": players_seen.get(v, v[-4:]),
            "kills": d["kills"],
            "headshots": d["headshots"],
        }
        for (a, v), d in sorted(duel_counts.items(), key=lambda kv: kv[1]["kills"], reverse=True)[:12]
    ]

    top_weapons = [
        {"weapon": name, "kills": count}
        for name, count in sorted(weapons_count.items(), key=lambda kv: kv[1], reverse=True)[:8]
    ]

    return {
        "sourceName": source_name,
        "mapName": map_name,
        "hasRadar": map_name in MAP_RADAR_META,
        "radarImageUrl": f"/radars/{map_name}.png" if map_name in MAP_RADAR_META else None,
        "lowerRadarImageUrl": f"/radars/{map_name}_lower.png" if "lower_z" in MAP_RADAR_META.get(map_name, {}) else None,
        "totalKills": len(kills),
        "players": [{"steamId64": k, "name": v} for k, v in sorted(players_seen.items(), key=lambda kv: kv[1].lower())],
        "topWeapons": top_weapons,
        "roundTimeline": round_timeline,
        "economySummary": economy_summary,
        "aimStats": aim_stats[:10],
        "clutchSummary": clutch_summary[:10],
        "flashStats": flash_stats[:10],
        "topDuels": top_duels,
        "utilityEvents": utility_events[:350],
        "events": kills,
    }
