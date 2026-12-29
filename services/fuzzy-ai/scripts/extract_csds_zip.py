import csv
import io
import pathlib
import time
import zipfile
from collections import Counter, defaultdict

import pandas as pd
import pyarrow.parquet as pq

SERVICE_ROOT = pathlib.Path(__file__).resolve().parents[1]
RAW_ZIP = SERVICE_ROOT / "data" / "raw" / "archive.zip"
OUTPUT_CSV = SERVICE_ROOT / "data" / "processed" / "csds_cs2_players.csv"

TRADE_WINDOW_TICKS = 320
UTILITY_WEAPONS = {
    "hegrenade",
    "inferno",
    "molotov",
    "incgrenade",
    "flashbang",
    "decoy",
    "smokegrenade",
}
AWP_WEAPONS = {"awp", "ssg08", "scar20", "g3sg1"}
SMG_WEAPONS = {"mp9", "mac10", "mp7", "mp5sd", "ump45", "p90", "bizon"}
PISTOL_WEAPONS = {
    "glock", "usp_silencer", "hkp2000", "p250", "fiveseven",
    "tec9", "cz75a", "deagle", "revolver", "elite",
}
HEAVY_WEAPONS = {"nova", "xm1014", "mag7", "sawedoff", "m249", "negev"}

CSV_COLUMNS = [
    "match_id",
    "map_name",
    "match_type",
    "match_date",
    "score_team_a",
    "score_team_b",
    "total_rounds",
    "player_id_fixed",
    "starting_side",
    "won_match",
    "round_win_share",
    "kills",
    "deaths",
    "assists",
    "adr",
    "kast",
    "entry_success",
    "first_kills",
    "first_deaths",
    "trade_kills",
    "clutch_winrate",
    "utility_damage",
    "flash_assists",
    "headshot_percent",
    "dominant_weapon_category",
]


def _classify_weapon(name: object) -> str:
    if name is None or pd.isna(name):
        return "Rifle"
    clean = str(name).strip().lower().removeprefix("weapon_")
    if clean in AWP_WEAPONS:
        return "AWP"
    if clean in SMG_WEAPONS:
        return "SMG"
    if clean in PISTOL_WEAPONS:
        return "Pistol"
    if clean in HEAVY_WEAPONS:
        return "Heavy"
    return "Rifle"


def _is_utility(name: object) -> bool:
    if name is None or pd.isna(name):
        return False
    clean = str(name).strip().lower().removeprefix("weapon_")
    return clean in UTILITY_WEAPONS


def _valid_pid(val: object) -> int | None:
    if val is None or pd.isna(val):
        return None
    try:
        num = int(val)
    except (TypeError, ValueError):
        return None
    return num if 0 <= num <= 64 else None


def _valid_team(val: object) -> int | None:
    if val is None or pd.isna(val):
        return None
    try:
        num = int(val)
    except (TypeError, ValueError):
        return None
    return num if num in (2, 3) else None


def _read_pq(zf: zipfile.ZipFile, member_name: str) -> pd.DataFrame | None:
    try:
        raw = zf.read(member_name)
    except KeyError:
        return None
    if not raw:
        return None
    return pq.read_table(io.BytesIO(raw)).to_pandas()


def process_match(zf: zipfile.ZipFile, prefix: str, match_id: str) -> list[dict[str, object]] | None:
    header_df = _read_pq(zf, f"{prefix}/header")
    pinfo_df = _read_pq(zf, f"{prefix}/player_info")
    deaths_df = _read_pq(zf, f"{prefix}/player_death")
    hurts_df = _read_pq(zf, f"{prefix}/player_hurt")
    rounds_df = _read_pq(zf, f"{prefix}/round_end")

    if header_df is None or header_df.empty or deaths_df is None or deaths_df.empty or rounds_df is None or rounds_df.empty:
        return None

    h = header_df.iloc[0]
    map_name = str(h.get("map_name") or "unknown").strip() or "unknown"
    match_type = str(h.get("match_type") or "unknown").strip()
    match_date = str(h.get("match_date") or "").strip()

    # strony startowe i identyfikatory graczy
    player_round_sides: dict[int, dict[int, int]] = defaultdict(dict)
    if pinfo_df is not None and not pinfo_df.empty and "player_id_fixed" in pinfo_df.columns:
        for _, row in pinfo_df.iterrows():
            pid = _valid_pid(row.get("player_id_fixed"))
            r_num = int(row["round"]) if not pd.isna(row.get("round")) else 1
            t_code = _valid_team(row.get("team_code"))
            if pid is not None and t_code is not None:
                player_round_sides[r_num][pid] = t_code

    for df in (deaths_df, hurts_df):
        if df is None or df.empty:
            continue
        for _, row in df.iterrows():
            r_num = int(row["round"]) if not pd.isna(row.get("round")) else 1
            for p_col, t_col in (("player_id_fixed", "player_team_code"), ("attacker_id_fixed", "attacker_team_code")):
                pid = _valid_pid(row.get(p_col))
                t_code = _valid_team(row.get(t_col))
                if pid is not None and t_code is not None:
                    player_round_sides[r_num][pid] = t_code

    starting_side: dict[int, int] = {}
    for r_num in sorted(player_round_sides.keys()):
        for pid, t_code in player_round_sides[r_num].items():
            starting_side.setdefault(pid, t_code)

    # zostawiamy tylko pelne mecze 5v5 (10 unikalnych graczy)
    team_a = {pid for pid, side in starting_side.items() if side == 3}
    team_b = {pid for pid, side in starting_side.items() if side == 2}
    if len(team_a) != 5 or len(team_b) != 5:
        return None

    round_winners: dict[int, int] = {}
    for _, row in rounds_df.iterrows():
        if pd.isna(row.get("round")):
            continue
        r_num = int(row["round"])
        w_code = _valid_team(row.get("winner_team_code"))
        if w_code is not None:
            round_winners[r_num] = w_code

    if len(round_winners) < 13:
        return None

    def infer_group_side(group: set[int], r_num: int, default_side: int) -> int:
        sides = player_round_sides.get(r_num, {})
        votes = Counter(sides[pid] for pid in group if pid in sides)
        return votes.most_common(1)[0][0] if votes else default_side

    score_a = 0
    score_b = 0
    for r_num, winner_side in sorted(round_winners.items()):
        a_side = infer_group_side(team_a, r_num, 3)
        b_side = infer_group_side(team_b, r_num, 2)
        if winner_side == a_side:
            score_a += 1
        elif winner_side == b_side:
            score_b += 1

    # sanity check wyniku z naglowkiem CSDS gdy jest dostepny
    hdr_ct = h.get("ct_starters_score_final")
    hdr_t = h.get("t_starters_score_final")
    if hdr_ct is not None and hdr_t is not None and not pd.isna(hdr_ct) and not pd.isna(hdr_t):
        hdr_ct_i, hdr_t_i = int(hdr_ct), int(hdr_t)
        if hdr_ct_i + hdr_t_i >= 13 and abs((hdr_ct_i + hdr_t_i) - (score_a + score_b)) <= 1:
            score_a, score_b = hdr_ct_i, hdr_t_i

    total_rounds = max(len(round_winners), score_a + score_b, 1)
    if total_rounds < 13 or total_rounds > 60:
        return None

    kills = Counter()
    deaths = Counter()
    assists = Counter()
    headshots = Counter()
    flash_assists = Counter()
    first_kills = Counter()
    first_deaths = Counter()
    trade_kills = Counter()
    total_damage = defaultdict(float)
    utility_damage = defaultdict(float)
    weapons_used: dict[int, Counter] = defaultdict(Counter)
    kast_rounds: dict[int, set[int]] = defaultdict(set)
    died_in_round: dict[int, set[int]] = defaultdict(set)
    clutch_attempts = Counter()
    clutch_wins = Counter()

    def same_team(p1: int, p2: int) -> bool:
        return (p1 in team_a and p2 in team_a) or (p1 in team_b and p2 in team_b)

    if hurts_df is not None and not hurts_df.empty:
        dmg_col = "effective_health_removed" if "effective_health_removed" in hurts_df.columns else "health_removed"
        for _, row in hurts_df.iterrows():
            att = _valid_pid(row.get("attacker_id_fixed"))
            vic = _valid_pid(row.get("player_id_fixed"))
            if att is None or vic is None or att == vic or same_team(att, vic):
                continue
            dmg = float(row[dmg_col]) if dmg_col in hurts_df.columns and not pd.isna(row[dmg_col]) else 0.0
            dmg = max(0.0, min(dmg, 100.0))
            total_damage[att] += dmg
            if _is_utility(row.get("weapon_name")):
                utility_damage[att] += dmg

    ordered_deaths = deaths_df.sort_values("tick") if "tick" in deaths_df.columns else deaths_df
    deaths_by_round: dict[int, list[dict]] = defaultdict(list)
    for _, row in ordered_deaths.iterrows():
        if pd.isna(row.get("round")):
            continue
        r_num = int(row["round"])
        if r_num in round_winners:
            deaths_by_round[r_num].append(row.to_dict())

    for r_num, events in deaths_by_round.items():
        alive_a = set(team_a)
        alive_b = set(team_b)
        clutch_marked: set[int] = set()
        first_blood_done = False
        recent_kills: list[tuple[int, int, int]] = []

        winner_side = round_winners.get(r_num)
        a_won_round = winner_side == infer_group_side(team_a, r_num, 3)
        b_won_round = winner_side == infer_group_side(team_b, r_num, 2)

        for ev in events:
            tick = int(ev["tick"]) if ev.get("tick") is not None and not pd.isna(ev["tick"]) else 0
            vic = _valid_pid(ev.get("player_id_fixed"))
            att = _valid_pid(ev.get("attacker_id_fixed"))
            ast = _valid_pid(ev.get("assister_id_fixed"))
            is_hs = bool(ev.get("is_headshot")) if ev.get("is_headshot") is not None and not pd.isna(ev.get("is_headshot")) else False
            is_fl = bool(ev.get("is_flash_assist")) if ev.get("is_flash_assist") is not None and not pd.isna(ev.get("is_flash_assist")) else False

            if vic is not None:
                deaths[vic] += 1
                died_in_round[r_num].add(vic)
                alive_a.discard(vic)
                alive_b.discard(vic)

            if att is not None and vic is not None and att != vic and not same_team(att, vic):
                kills[att] += 1
                kast_rounds[att].add(r_num)
                weapons_used[att][_classify_weapon(ev.get("weapon_name"))] += 1
                if is_hs:
                    headshots[att] += 1

                if not first_blood_done:
                    first_kills[att] += 1
                    first_deaths[vic] += 1
                    first_blood_done = True

                for prev_tick, prev_att, prev_vic in recent_kills:
                    if prev_att == vic and (tick == 0 or tick - prev_tick <= TRADE_WINDOW_TICKS) and same_team(att, prev_vic):
                        trade_kills[att] += 1
                        kast_rounds[prev_vic].add(r_num)
                        break
                recent_kills.append((tick, att, vic))

            if ast is not None and ast != vic and ast != att:
                assists[ast] += 1
                kast_rounds[ast].add(r_num)
                if is_fl:
                    flash_assists[ast] += 1

            if len(alive_a) == 1 and len(alive_b) >= 1:
                clutcher = next(iter(alive_a))
                if clutcher not in clutch_marked:
                    clutch_marked.add(clutcher)
                    clutch_attempts[clutcher] += 1
                    if a_won_round:
                        clutch_wins[clutcher] += 1
            elif len(alive_b) == 1 and len(alive_a) >= 1:
                clutcher = next(iter(alive_b))
                if clutcher not in clutch_marked:
                    clutch_marked.add(clutcher)
                    clutch_attempts[clutcher] += 1
                    if b_won_round:
                        clutch_wins[clutcher] += 1

    all_players = sorted(team_a | team_b)
    for r_num in round_winners.keys():
        for pid in all_players:
            if pid not in died_in_round[r_num]:
                kast_rounds[pid].add(r_num)

    a_won_match = score_a > score_b
    is_draw = score_a == score_b
    rows: list[dict[str, object]] = []

    for pid in all_players:
        is_a = pid in team_a
        team_score = score_a if is_a else score_b
        won = False if is_draw else (a_won_match if is_a else not a_won_match)
        k = kills[pid]
        fk = first_kills[pid]
        fd = first_deaths[pid]
        cl_att = clutch_attempts[pid]

        rows.append(
            {
                "match_id": match_id,
                "map_name": map_name,
                "match_type": match_type,
                "match_date": match_date,
                "score_team_a": score_a,
                "score_team_b": score_b,
                "total_rounds": total_rounds,
                "player_id_fixed": pid,
                "starting_side": "CT" if is_a else "T",
                "won_match": won,
                "round_win_share": round(team_score / total_rounds, 4),
                "kills": k,
                "deaths": deaths[pid],
                "assists": assists[pid],
                "adr": round(total_damage[pid] / total_rounds, 2),
                "kast": round((len(kast_rounds[pid]) / total_rounds) * 100.0, 2),
                "entry_success": round((fk / (fk + fd)) * 100.0, 2) if (fk + fd) > 0 else 0.0,
                "first_kills": fk,
                "first_deaths": fd,
                "trade_kills": trade_kills[pid],
                "clutch_winrate": round((clutch_wins[pid] / cl_att) * 100.0, 2) if cl_att > 0 else 0.0,
                "utility_damage": round(utility_damage[pid] / total_rounds, 2),
                "flash_assists": round(flash_assists[pid] / total_rounds, 3),
                "headshot_percent": round((headshots[pid] / k) * 100.0, 2) if k > 0 else 0.0,
                "dominant_weapon_category": weapons_used[pid].most_common(1)[0][0] if weapons_used[pid] else "Rifle",
            }
        )

    return rows


def main() -> None:
    t0 = time.perf_counter()
    OUTPUT_CSV.parent.mkdir(parents=True, exist_ok=True)
    ok_matches = 0
    skipped = 0
    errors = 0
    total_rows = 0

    with zipfile.ZipFile(RAW_ZIP) as zf, OUTPUT_CSV.open("w", newline="", encoding="utf-8") as out:
        prefixes = sorted(
            {str(pathlib.PurePosixPath(i.filename).parent) for i in zf.infolist() if i.filename.endswith("/player_death")}
        )
        writer = csv.DictWriter(out, fieldnames=CSV_COLUMNS)
        writer.writeheader()

        for idx, prefix in enumerate(prefixes, start=1):
            match_id = pathlib.PurePosixPath(prefix).name
            try:
                rows = process_match(zf, prefix, match_id)
                if not rows:
                    skipped += 1
                    continue
                writer.writerows(rows)
                ok_matches += 1
                total_rows += len(rows)
            except Exception:
                errors += 1
                continue

            if idx % 200 == 0 or idx == len(prefixes):
                print(f"[{idx}/{len(prefixes)}] ok={ok_matches}, skipped={skipped}, errors={errors}, rows={total_rows}")

    dt = time.perf_counter() - t0
    size_mb = OUTPUT_CSV.stat().st_size / 1024 / 1024
    print(f"DONE: {ok_matches} meczow 5v5, {total_rows} wierszy -> {OUTPUT_CSV} ({size_mb:.2f} MB, {dt:.1f}s)")


if __name__ == "__main__":
    main()
