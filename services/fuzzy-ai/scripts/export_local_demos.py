import argparse
import csv
from pathlib import Path
import sys
import time

# pozwala uruchamiac skrypt bez recznego ustawiania PYTHONPATH
SERVICE_ROOT = Path(__file__).resolve().parents[1]
if str(SERVICE_ROOT) not in sys.path:
    sys.path.insert(0, str(SERVICE_ROOT))

from app.parser.demo_extractor import extract_match_from_demo
from app.schemas import ReplayStatus

CSV_COLUMNS = [
    "match_id",
    "source_file",
    "map_name",
    "played_at_utc",
    "score_team_a",
    "score_team_b",
    "total_rounds",
    "player_count",
    "is_5v5",
    "steam_id64",
    "team_side",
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
    "impact_rating",
    "consistency_index",
    "dominant_weapon_category",
]


def export_demos(demos_dir: Path, output_csv: Path) -> None:
    dem_files = sorted(
        [p for p in demos_dir.iterdir() if p.is_file() and (p.name.lower().endswith(".dem") or p.name.lower().endswith(".dem.bz2"))]
    )
    if not dem_files:
        raise SystemExit(f"Brak plikow .dem/.dem.bz2 w katalogu: {demos_dir}")

    output_csv.parent.mkdir(parents=True, exist_ok=True)
    rows: list[dict[str, object]] = []
    parsed_matches = 0
    failed_matches = 0
    t_start = time.perf_counter()

    for idx, demo_path in enumerate(dem_files, start=1):
        t0 = time.perf_counter()
        result = extract_match_from_demo(str(demo_path))
        dt = time.perf_counter() - t0

        if result.replay_status != ReplayStatus.PARSED or not result.players:
            failed_matches += 1
            print(f"[{idx}/{len(dem_files)}] SKIP {demo_path.name}: {result.error_message}")
            continue

        total_rounds = max(result.score_team_a + result.score_team_b, 1)
        player_count = len(result.players)
        is_5v5 = player_count == 10

        # wyznaczamy udzial wygranych rund druzyny gracza (przydatne pozniej w ANFIS)
        winning_score = max(result.score_team_a, result.score_team_b)
        losing_score = min(result.score_team_a, result.score_team_b)
        is_draw = result.score_team_a == result.score_team_b

        for player in result.players:
            if is_draw:
                team_rounds_won = result.score_team_a
            else:
                team_rounds_won = winning_score if player.won_match else losing_score
            round_win_share = round(team_rounds_won / total_rounds, 4)

            rows.append(
                {
                    "match_id": result.match_id,
                    "source_file": demo_path.name,
                    "map_name": result.map_name,
                    "played_at_utc": result.played_at_utc.isoformat() if result.played_at_utc else "",
                    "score_team_a": result.score_team_a,
                    "score_team_b": result.score_team_b,
                    "total_rounds": total_rounds,
                    "player_count": player_count,
                    "is_5v5": is_5v5,
                    "steam_id64": player.steam_id64,
                    "team_side": player.team_side,
                    "won_match": player.won_match,
                    "round_win_share": round_win_share,
                    "kills": player.kills,
                    "deaths": player.deaths,
                    "assists": player.assists,
                    "adr": player.adr,
                    "kast": player.kast,
                    "entry_success": player.entry_success,
                    "first_kills": player.first_kills,
                    "first_deaths": player.first_deaths,
                    "trade_kills": player.trade_kills,
                    "clutch_winrate": player.clutch_winrate,
                    "utility_damage": player.utility_damage,
                    "flash_assists": player.flash_assists,
                    "headshot_percent": player.headshot_percent,
                    "impact_rating": player.impact_rating,
                    "consistency_index": player.consistency_index,
                    "dominant_weapon_category": player.dominant_weapon_category,
                }
            )

        parsed_matches += 1
        print(
            f"[{idx}/{len(dem_files)}] OK {demo_path.name} -> "
            f"{result.map_name} {result.score_team_a}:{result.score_team_b} "
            f"({player_count} graczy, {dt:.2f}s)"
        )

    with output_csv.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=CSV_COLUMNS)
        writer.writeheader()
        writer.writerows(rows)

    total_dt = time.perf_counter() - t_start
    print(
        f"GOTOWE: {parsed_matches} meczow sparsowanych, {failed_matches} pominietych, "
        f"{len(rows)} wierszy graczy -> {output_csv} ({total_dt:.2f}s)"
    )


def main() -> None:
    parser = argparse.ArgumentParser(description="Eksportuje lokalne pliki .dem CS2 do CSV.")
    parser.add_argument("--demos-dir", type=Path, required=True, help="Katalog z plikami .dem/.dem.bz2")
    parser.add_argument(
        "--output",
        type=Path,
        default=SERVICE_ROOT / "data" / "processed" / "own_cs2_matches.csv",
        help="Sciezka wyjsciowego pliku CSV",
    )
    args = parser.parse_args()
    export_demos(args.demos_dir, args.output)


if __name__ == "__main__":
    main()
