import pathlib

import pandas as pd

DATA_DIR = pathlib.Path(__file__).resolve().parent.parent / "data" / "processed"

df = pd.read_csv(DATA_DIR / "csds_cs2_players.csv")

zero_kda = (df["kills"] == 0) & (df["deaths"] == 0) & (df["assists"] == 0)

bad_matches = df.loc[zero_kda, "match_id"].unique()

df_clean = df[~df["match_id"].isin(bad_matches)].copy()


print(len(df))
print(df["match_id"].nunique())
print(df_clean["match_id"].nunique())
print(len(bad_matches))
print(len(df_clean))
print(((df_clean["adr"] < 20) & (df_clean["kast"] > 80)).sum())

df_clean.to_csv(DATA_DIR / "csds_cs2_players_clean.csv", index=False)
