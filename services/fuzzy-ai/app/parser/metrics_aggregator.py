from collections import Counter, defaultdict
from math import sqrt

import pandas as pd

from app.schemas import IngestCallbackPlayerDto

# 5 sekund przy 64 tickach na sekunde (standardowy tickrate CS2)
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

WEAPON_CATEGORIES = {
    "awp": "AWP",
    "ssg08": "AWP",
    "scar20": "AWP",
    "g3sg1": "AWP",
    "ak47": "Rifle",
    "m4a1": "Rifle",
    "m4a1_silencer": "Rifle",
    "aug": "Rifle",
    "sg556": "Rifle",
    "famas": "Rifle",
    "galilar": "Rifle",
    "mp9": "SMG",
    "mac10": "SMG",
    "mp7": "SMG",
    "mp5sd": "SMG",
    "ump45": "SMG",
    "p90": "SMG",
    "bizon": "SMG",
    "glock": "Pistol",
    "usp_silencer": "Pistol",
    "hkp2000": "Pistol",
    "p250": "Pistol",
    "fiveseven": "Pistol",
    "tec9": "Pistol",
    "cz75a": "Pistol",
    "deagle": "Pistol",
    "revolver": "Pistol",
    "elite": "Pistol",
    "nova": "Heavy",
    "xm1014": "Heavy",
    "mag7": "Heavy",
    "sawedoff": "Heavy",
    "m249": "Heavy",
    "negev": "Heavy",
}


def normalize_steam_id(value: object) -> str | None:
    if value is None or pd.isna(value):
        return None
    text = str(value).strip()
    if text.endswith(".0"):
        text = text[:-2]
    if len(text) == 17 and text.startswith("7656119") and text.isdigit():
        return text
    return None


def classify_weapon(weapon_name: object) -> str:
    if weapon_name is None or pd.isna(weapon_name):
        return "Rifle"
    clean = str(weapon_name).strip().lower().removeprefix("weapon_")
    return WEAPON_CATEGORIES.get(clean, "Rifle")


def is_utility_weapon(weapon_name: object) -> bool:
    if weapon_name is None or pd.isna(weapon_name):
        return False
    clean = str(weapon_name).strip().lower().removeprefix("weapon_")
    return clean in UTILITY_WEAPONS


def normalize_team_num(value: object) -> int | None:
    if value is None or pd.isna(value):
        return None
    if isinstance(value, str):
        upper = value.strip().upper()
        if upper == "T":
            return 2
        if upper == "CT":
            return 3
    try:
        num = int(value)
    except (TypeError, ValueError):
        return None
    return num if num in (2, 3) else None


def _col(df: pd.DataFrame, *names: str) -> str | None:
    for name in names:
        if name in df.columns:
            return name
    return None


def _filter_warmup(df: pd.DataFrame) -> pd.DataFrame:
    if df is None or df.empty or "is_warmup_period" not in df.columns:
        return df
    mask = ~df["is_warmup_period"].fillna(False).astype(bool)
    return df.loc[mask]


def _events_start_at_zero(*dfs: pd.DataFrame) -> bool:
    for df in dfs:
        if df is None or df.empty:
            continue
        r_col = _col(df, "total_rounds_played", "round")
        if r_col:
            valid = df[r_col].dropna()
            if not valid.empty and int(valid.min()) == 0:
                return True
    return False


def aggregate_match_metrics(
    player_info_df: pd.DataFrame,
    deaths_df: pd.DataFrame,
    hurts_df: pd.DataFrame,
    round_ends_df: pd.DataFrame,
) -> tuple[int, int, list[IngestCallbackPlayerDto]]:
    """agreguje surowe zdarzenia z dema CS2 na wynik meczu i statystyki graczy."""
    deaths_df = _filter_warmup(deaths_df)
    hurts_df = _filter_warmup(hurts_df)
    round_ends_df = _filter_warmup(round_ends_df)

    starting_side: dict[str, int] = {}
    player_round_sides: dict[int, dict[str, int]] = defaultdict(dict)

    round_winners: dict[int, int] = {}
    if round_ends_df is not None and not round_ends_df.empty:
        r_col = _col(round_ends_df, "round", "total_rounds_played")
        w_col = _col(round_ends_df, "winner")
        for idx, row in round_ends_df.iterrows():
            r_num = int(row[r_col]) if r_col and not pd.isna(row[r_col]) else int(idx) + 1
            winner_num = normalize_team_num(row[w_col]) if w_col else None
            if winner_num in (2, 3):
                round_winners[r_num] = winner_num

    # w CS2 demoparser2 zdarzenia w 1. rundzie maja total_rounds_played=0, a round_end ma juz 1
    event_round_offset = (
        1
        if round_winners and min(round_winners.keys()) >= 1 and _events_start_at_zero(deaths_df, hurts_df)
        else 0
    )

    # rejestrujemy strony graczy w rundach ze zdarzen smierci i obrazen
    for df in (deaths_df, hurts_df):
        if df is None or df.empty:
            continue
        r_col = _col(df, "total_rounds_played", "round")
        for _, row in df.iterrows():
            raw_r = int(row[r_col]) if r_col and not pd.isna(row[r_col]) else 1
            r_num = raw_r + event_round_offset if r_col else raw_r
            for sid_name, team_name in (
                ("attacker_steamid", "attacker_team_num"),
                ("user_steamid", "user_team_num"),
            ):
                if sid_name in df.columns:
                    sid = normalize_steam_id(row[sid_name])
                    t_num = normalize_team_num(row[team_name]) if team_name in df.columns else None
                    if sid and t_num in (2, 3):
                        player_round_sides[r_num][sid] = t_num

    # strony startowe bierzemy z pierwszej zaobserwowanej rundy, bo player_info ma stan koncowy
    if player_round_sides:
        first_round = min(player_round_sides.keys())
        for sid, t_num in player_round_sides[first_round].items():
            starting_side.setdefault(sid, t_num)
        for r_num in sorted(player_round_sides.keys()):
            for sid, t_num in player_round_sides[r_num].items():
                if sid not in starting_side:
                    starting_side[sid] = t_num

    if player_info_df is not None and not player_info_df.empty:
        sid_col = _col(player_info_df, "steamid", "steam_id", "XUID")
        team_col = _col(player_info_df, "team_number", "team_num")
        if sid_col:
            for _, row in player_info_df.iterrows():
                sid = normalize_steam_id(row[sid_col])
                if not sid:
                    continue
                team_num = normalize_team_num(row[team_col]) if team_col else None
                if team_num in (2, 3):
                    starting_side.setdefault(sid, team_num)
                else:
                    starting_side.setdefault(sid, 3)

    all_players = sorted(starting_side.keys())
    if not all_players:
        return 0, 0, []

    # Team A to gracze startujacy jako CT (3), Team B jako T (2)
    team_a_players = {sid for sid, side in starting_side.items() if side == 3}
    team_b_players = {sid for sid, side in starting_side.items() if side == 2}
    if not team_a_players and all_players:
        half = len(all_players) // 2
        team_a_players = set(all_players[:half])
        team_b_players = set(all_players[half:])

    # wyliczamy wynik calego meczu biorac pod uwage zmiane stron po polowie
    score_team_a = 0
    score_team_b = 0
    for r_num, winner_side in sorted(round_winners.items()):
        sides_in_round = player_round_sides.get(r_num, {})
        a_side = _infer_group_side(team_a_players, sides_in_round, default_side=3)
        b_side = _infer_group_side(team_b_players, sides_in_round, default_side=2)
        if winner_side == a_side:
            score_team_a += 1
        elif winner_side == b_side:
            score_team_b += 1

    # jesli demo ma pelne round_end, ignorujemy w liczniku rund ewentualne kille po ostatniej rundzie
    rounds_observed = set(round_winners.keys()) if round_winners else set(player_round_sides.keys())
    total_rounds = max(len(rounds_observed), score_team_a + score_team_b, 1)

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
    damage_per_round: dict[str, dict[int, float]] = defaultdict(lambda: defaultdict(float))
    weapons_used: dict[str, Counter] = defaultdict(Counter)
    kast_rounds: dict[str, set[int]] = defaultdict(set)
    died_in_round: dict[int, set[str]] = defaultdict(set)
    clutch_attempts = Counter()
    clutch_wins = Counter()

    if hurts_df is not None and not hurts_df.empty:
        sort_col = "tick" if "tick" in hurts_df.columns else None
        ordered_hurts = hurts_df.sort_values(sort_col) if sort_col else hurts_df
        r_col = _col(ordered_hurts, "total_rounds_played", "round")
        dmg_col = _col(ordered_hurts, "dmg_health_real", "dmg_health")
        has_real_dmg = dmg_col == "dmg_health_real"
        has_health_col = "health" in ordered_hurts.columns
        wep_col = _col(ordered_hurts, "weapon")
        remaining_hp: dict[tuple[int, str], float] = {}

        for _, row in ordered_hurts.iterrows():
            attacker = normalize_steam_id(row["attacker_steamid"]) if "attacker_steamid" in ordered_hurts.columns else None
            victim = normalize_steam_id(row["user_steamid"]) if "user_steamid" in ordered_hurts.columns else None
            if not attacker or not victim or attacker == victim:
                continue
            if _same_team(attacker, victim, team_a_players, team_b_players):
                continue

            raw_r = int(row[r_col]) if r_col and not pd.isna(row[r_col]) else 1
            r_num = raw_r + event_round_offset if r_col else raw_r
            dmg = float(row[dmg_col]) if dmg_col and not pd.isna(row[dmg_col]) else 0.0

            # w CS2 dmg_health potrafi przekroczyc pozostale HP ofiary (overkill)
            if not has_real_dmg and has_health_col and not pd.isna(row["health"]):
                hp_key = (r_num, victim)
                prev_hp = remaining_hp.get(hp_key, 100.0)
                dmg = max(0.0, min(dmg, prev_hp))
                rem_hp = max(0.0, float(row["health"]))
                remaining_hp[hp_key] = min(prev_hp, rem_hp)
            else:
                dmg = max(0.0, min(dmg, 100.0))

            total_damage[attacker] += dmg
            damage_per_round[attacker][r_num] += dmg
            if wep_col and is_utility_weapon(row[wep_col]):
                utility_damage[attacker] += dmg

    if deaths_df is not None and not deaths_df.empty:
        sort_col = "tick" if "tick" in deaths_df.columns else None
        ordered_deaths = deaths_df.sort_values(sort_col) if sort_col else deaths_df
        r_col = _col(ordered_deaths, "total_rounds_played", "round")

        deaths_by_round: dict[int, list[dict]] = defaultdict(list)
        for _, row in ordered_deaths.iterrows():
            raw_r = int(row[r_col]) if r_col and not pd.isna(row[r_col]) else 1
            r_num = raw_r + event_round_offset if r_col else raw_r
            deaths_by_round[r_num].append(row.to_dict())

        for r_num, events in deaths_by_round.items():
            # sledzimy zywe sklady w danej rundzie do wykrycia sytuacji 1vX (clutch)
            alive_a = set(team_a_players)
            alive_b = set(team_b_players)
            clutch_marked: set[str] = set()
            first_blood_done = False

            # zapamietujemy smierci w tej rundzie (ofiara -> (tick, zabojca)) pod trade & KAST
            recent_kills: list[tuple[int, str, str]] = []

            for ev in events:
                tick = int(ev.get("tick") or 0)
                victim = normalize_steam_id(ev.get("user_steamid"))
                attacker = normalize_steam_id(ev.get("attacker_steamid"))
                assister = normalize_steam_id(ev.get("assister_steamid"))
                weapon = ev.get("weapon")
                is_hs = bool(ev.get("headshot")) if ev.get("headshot") is not None else False
                is_flash_assist = bool(ev.get("assistedflash")) if ev.get("assistedflash") is not None else False

                if victim:
                    deaths[victim] += 1
                    died_in_round[r_num].add(victim)
                    alive_a.discard(victim)
                    alive_b.discard(victim)

                if attacker and attacker != victim and not _same_team(attacker, victim, team_a_players, team_b_players):
                    kills[attacker] += 1
                    kast_rounds[attacker].add(r_num)
                    weapons_used[attacker][classify_weapon(weapon)] += 1
                    if is_hs:
                        headshots[attacker] += 1

                    if not first_blood_done:
                        first_kills[attacker] += 1
                        if victim:
                            first_deaths[victim] += 1
                        first_blood_done = True

                    # sprawdzenie czy ten kill to trade za smierc kolegi z druzyny w ciagu 5s
                    if victim:
                        for prev_tick, prev_attacker, prev_victim in recent_kills:
                            if (
                                prev_attacker == victim
                                and (tick == 0 or tick - prev_tick <= TRADE_WINDOW_TICKS)
                                and _same_team(attacker, prev_victim, team_a_players, team_b_players)
                            ):
                                trade_kills[attacker] += 1
                                kast_rounds[prev_victim].add(r_num)
                                break
                        recent_kills.append((tick, attacker, victim))

                if assister and assister != victim and assister != attacker:
                    assists[assister] += 1
                    kast_rounds[assister].add(r_num)
                    if is_flash_assist:
                        flash_assists[assister] += 1

                # czy po tej smierci ktorys z zespolow zostal w sytuacji 1vX?
                if len(alive_a) == 1 and len(alive_b) >= 1:
                    clutcher = next(iter(alive_a))
                    if clutcher not in clutch_marked:
                        clutch_marked.add(clutcher)
                        clutch_attempts[clutcher] += 1
                        if _did_group_win_round(r_num, team_a_players, round_winners, player_round_sides, default_side=3):
                            clutch_wins[clutcher] += 1
                elif len(alive_b) == 1 and len(alive_a) >= 1:
                    clutcher = next(iter(alive_b))
                    if clutcher not in clutch_marked:
                        clutch_marked.add(clutcher)
                        clutch_attempts[clutcher] += 1
                        if _did_group_win_round(r_num, team_b_players, round_winners, player_round_sides, default_side=2):
                            clutch_wins[clutcher] += 1

    # przezycie rundy (S w KAST)
    all_round_ids = sorted(rounds_observed) if rounds_observed else list(range(1, total_rounds + 1))
    for r_num in all_round_ids:
        for sid in all_players:
            if sid not in died_in_round[r_num]:
                kast_rounds[sid].add(r_num)

    team_a_won = score_team_a >= score_team_b
    result_players: list[IngestCallbackPlayerDto] = []

    for sid in all_players:
        is_team_a = sid in team_a_players
        team_side = "CT" if starting_side.get(sid, 3) == 3 else "T"
        won_match = team_a_won if is_team_a else not team_a_won

        k = kills[sid]
        d = deaths[sid]
        a = assists[sid]
        fk = first_kills[sid]
        fd = first_deaths[sid]
        tk = trade_kills[sid]

        adr = round(total_damage[sid] / total_rounds, 2)
        kast = round((len(kast_rounds[sid]) / total_rounds) * 100.0, 2)
        entry_attempts = fk + fd
        entry_success = round((fk / entry_attempts) * 100.0, 2) if entry_attempts > 0 else 0.0
        cl_att = clutch_attempts[sid]
        clutch_wr = round((clutch_wins[sid] / cl_att) * 100.0, 2) if cl_att > 0 else 0.0
        util_dmg = round(utility_damage[sid] / total_rounds, 2)
        fl_assists = round(flash_assists[sid] / total_rounds, 2)
        hs_pct = round((headshots[sid] / k) * 100.0, 2) if k > 0 else 0.0

        impact = round(
            max(0.0, 2.13 * (k / total_rounds) + 0.42 * (a / total_rounds) + 0.35 * ((fk - fd) / total_rounds) - 0.41),
            3,
        )
        consistency = _compute_consistency(damage_per_round[sid], all_round_ids)
        dominant_weapon = weapons_used[sid].most_common(1)[0][0] if weapons_used[sid] else "Rifle"

        result_players.append(
            IngestCallbackPlayerDto(
                steam_id64=sid,
                team_side=team_side,
                won_match=won_match,
                kills=k,
                deaths=d,
                assists=a,
                adr=adr,
                kast=kast,
                entry_success=entry_success,
                first_kills=fk,
                first_deaths=fd,
                trade_kills=tk,
                clutch_winrate=clutch_wr,
                utility_damage=util_dmg,
                flash_assists=fl_assists,
                headshot_percent=hs_pct,
                impact_rating=impact,
                consistency_index=consistency,
                dominant_weapon_category=dominant_weapon,
            )
        )

    return score_team_a, score_team_b, result_players


def _same_team(p1: str, p2: str, team_a: set[str], team_b: set[str]) -> bool:
    return (p1 in team_a and p2 in team_a) or (p1 in team_b and p2 in team_b)


def _infer_group_side(group: set[str], sides_in_round: dict[str, int], default_side: int) -> int:
    votes = Counter(sides_in_round[sid] for sid in group if sid in sides_in_round)
    if votes:
        return votes.most_common(1)[0][0]
    return default_side


def _did_group_win_round(
    r_num: int,
    group: set[str],
    round_winners: dict[int, int],
    player_round_sides: dict[int, dict[str, int]],
    default_side: int,
) -> bool:
    winner = round_winners.get(r_num)
    if winner is None:
        return False
    group_side = _infer_group_side(group, player_round_sides.get(r_num, {}), default_side)
    return winner == group_side


def _compute_consistency(dmg_by_round: dict[int, float], all_rounds: list[int]) -> float:
    if not all_rounds:
        return 0.5
    values = [dmg_by_round.get(r, 0.0) for r in all_rounds]
    mean = sum(values) / len(values)
    variance = sum((v - mean) ** 2 for v in values) / len(values)
    std_dev = sqrt(variance)
    return round(max(0.0, min(1.0, 1.0 - (std_dev / 110.0))), 3)
