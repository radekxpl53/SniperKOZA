import pathlib
import numpy as np
import pandas as pd

RAW_DIR = pathlib.Path(__file__).resolve().parent.parent / "data" / "raw"
PROC_DIR = pathlib.Path(__file__).resolve().parent.parent / "data" / "processed"

OUTPUT_COLUMNS = ["source", "group_id", "team_label", "total_rounds", "adr_avg", "kast_avg", "adr_std", "kast_std", "assists_per_round", "kddiff_per_round", "round_win_share"]

def build_from_long_format(df: pd.DataFrame, source_name: str, side_col: str):
    rows = []
    grouped = df.groupby(by = ["match_id", side_col], sort=False)

    for (match_id, side), group in grouped:
        if len(group) != 5: continue

        total_rounds = float(group["total_rounds"].iloc[0])
        if total_rounds <= 0.0: continue

        y = float(group["round_win_share"].iloc[0])

        adr_values = group["adr"].to_numpy(dtype=float)
        kast_values = group["kast"].to_numpy(dtype=float)

        adr_avg = float(np.mean(adr_values))
        kast_avg = float(np.mean(kast_values))
        adr_std = float(np.std(adr_values, ddof=0))
        kast_std = float(np.std(kast_values, ddof=0))

        assists_sum = float(group["assists"].sum())
        assists_per_round = assists_sum / (5.0 * total_rounds)
        kills_sum = float(group["kills"].sum())
        deaths_sum = float(group["deaths"].sum())
        kddiff_per_round = (kills_sum - deaths_sum) / (5.0 * total_rounds)

        row = {
            "source":source_name,
            "group_id": source_name + "_" + str(match_id),
            "team_label":str(side),
            "total_rounds":total_rounds,
            "adr_avg":adr_avg,
            "kast_avg":kast_avg,
            "adr_std":adr_std,
            "kast_std":kast_std,
            "assists_per_round":assists_per_round,
            "kddiff_per_round":kddiff_per_round,
            "round_win_share": y
        }

        rows.append(row)

    return pd.DataFrame(data=rows, columns=OUTPUT_COLUMNS)

def build_from_archive2(df: pd.DataFrame):
    mask = df["is_total"] == False
    maps_df = df[mask].copy()

    parts = []

    for team_num in (1,2):
        prefix = "team" + str(team_num) + "_player"
        adr_cols = []
        kast_cols = []
        assists_cols = []
        kddiff_cols = []

        for p in range(1,6):
            adr_cols.append(prefix+str(p)+"_adr")
            kast_cols.append(prefix+str(p)+"_kast")
            assists_cols.append(prefix+str(p)+"_assists")
            kddiff_cols.append(prefix+str(p)+"_kddiff")

        if team_num == 1:
            own_score_col = "score1_game"
        else:
            own_score_col = "score2_game"

        if team_num == 1:
            opp_score_col = "score2_game"
        else:
            opp_score_col = "score1_game"

        team_label_col = "team" + str(team_num)

        adr_mat = maps_df[adr_cols].to_numpy(dtype=float)
        kast_mat = maps_df[kast_cols].to_numpy(dtype=float)
        assists_mat = maps_df[assists_cols].to_numpy(dtype=float)
        kddiff_mat = maps_df[kddiff_cols].to_numpy(dtype=float)

        score_own = maps_df[own_score_col].to_numpy(dtype=float)
        score_opp = maps_df[opp_score_col].to_numpy(dtype=float)

        total_rounds = score_own + score_opp

        valid_mask = (
                (total_rounds > 0.0)
                & np.isfinite(score_own)
                & np.isfinite(score_opp)
                & np.isfinite(adr_mat).all(axis=1)
                & np.isfinite(kast_mat).all(axis=1)
                & np.isfinite(assists_mat).all(axis=1)
                & np.isfinite(kddiff_mat).all(axis=1)
        )

        adr_mat = adr_mat[valid_mask]
        kast_mat = kast_mat[valid_mask]
        assists_mat = assists_mat[valid_mask]
        kddiff_mat = kddiff_mat[valid_mask]

        score_own = score_own[valid_mask]
        total_rounds = total_rounds[valid_mask]

        valid_maps = maps_df[valid_mask]

        part_df = pd.DataFrame(data={
            "source": "archive2",
            "group_id": "archive2_"+valid_maps["game_id"].astype(dtype=str),
            "team_label": valid_maps[team_label_col].astype(dtype=str),
            "total_rounds": total_rounds,
            "adr_avg": np.mean(adr_mat, axis=1),
            "kast_avg": np.mean(kast_mat, axis=1),
            "adr_std": np.std(adr_mat, axis=1, ddof=0),
            "kast_std": np.std(kast_mat, axis=1, ddof=0),
            "assists_per_round": assists_mat.sum(axis=1) / (5.0 * total_rounds),
            "kddiff_per_round": kddiff_mat.sum(axis=1) / (5.0 * total_rounds),
            "round_win_share": score_own / total_rounds
        }, columns=OUTPUT_COLUMNS)

        parts.append(part_df)

    combined = pd.concat(objs=parts, ignore_index=True)
    counts = combined["group_id"].value_counts()
    complete_ids = counts[counts == 2].index

    complete_mask = combined["group_id"].isin(values=complete_ids)

    return combined[complete_mask].reset_index(drop=True)

if __name__ == "__main__":
    csds_raw = pd.read_csv(PROC_DIR / "csds_cs2_players_clean.csv")
    csds_squads = build_from_long_format(csds_raw, "csds", "starting_side")

    own_raw = pd.read_csv(PROC_DIR / "own_cs2_matches.csv")
    own_mask = own_raw["is_5v5"] == True
    own_5v5 = own_raw[own_mask].copy()
    own_squads = build_from_long_format(own_5v5, "own", "team_side")

    a2_raw = pd.read_csv(RAW_DIR / "archive (2)" / "cs2_all_tiers_games.csv")
    a2_squads = build_from_archive2(a2_raw)

    outputs = [("anfis_squads_csds.csv",csds_squads), ("anfis_squads_own.csv", own_squads), ("anfis_squads_archive2.csv", a2_squads)]

    for filename, out_df in outputs:
        out_df.to_csv(PROC_DIR / filename, index=False)
        has_na = out_df.isna().any().any()
        n_matches = out_df["group_id"].nunique()
        mean_y = out_df["round_win_share"].mean()
        print(f"Filename: {filename}\nLen: {len(out_df)}\nN_matches: {n_matches}\nHas_na: {has_na}\nMean_y: {mean_y}")