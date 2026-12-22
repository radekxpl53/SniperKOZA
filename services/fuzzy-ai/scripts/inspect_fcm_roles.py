import pathlib
import numpy as np
import pandas as pd

from app.fuzzy.fcm import (
    fuzzy_c_means,
    partition_coefficient,
    partition_entropy,
    xie_beni_index,
)

CSV_PATH = pathlib.Path(__file__).resolve().parent.parent / "data" / "processed"
COLUMNS = [
    "adr",
    "kast",
    "entry_success",
    "utility_damage",
    "clutch_winrate",
    "flash_assists",
    "headshot_percent",
]
CONFIGS = [(5, 1.15), (6, 1.15), (6, 1.35), (7, 1.25), (8, 1.15)]
MAX_ITER = 300
SEED = 42

pd.set_option("display.max_columns", 25)
pd.set_option("display.width", 180)

df1 = pd.read_csv(CSV_PATH / "csds_cs2_players_clean.csv")
df2 = pd.read_csv(CSV_PATH / "own_cs2_matches.csv")
df2 = df2[df2["is_5v5"] == True].copy()

df1["source"] = "csds"
df2["source"] = "own"

keep_cols = COLUMNS + ["source", "dominant_weapon_category", "won_match"]
df_all = pd.concat([df1[keep_cols], df2[keep_cols]], ignore_index=True)

if len(df_all) == 0 or df_all[COLUMNS].isna().any().any():
    raise ValueError("Błąd przy łączeniu datasetów (pusta tabela lub NaN)")

X = df_all[COLUMNS].to_numpy(dtype=float)
col_mean = X.mean(axis=0)
col_std = X.std(axis=0)
if np.any(col_std == 0):
    raise ValueError("Odchylenie standardowe wynosi 0")
X_scaled = (X - col_mean) / col_std

own_mask = (df_all["source"] == "own").to_numpy()

print(f"Total rows: {len(df_all)} (csds={int((~own_mask).sum())}, own={int(own_mask.sum())})")

for k, m in CONFIGS:
    res = fuzzy_c_means(X_scaled, n_clusters=k, m=m, max_iter=MAX_ITER, seed=SEED)
    labels = res["labels"]
    mem = res["membership"]

    pc = partition_coefficient(mem)
    pe = partition_entropy(mem)
    xb = xie_beni_index(X_scaled, mem, res["centers"], m)

    print(f"\n================ k={k}, m={m} ================")
    print(
        f"n_iter={res['n_iter']}, converged={res['converged']}, "
        f"max_mem={mem.max(axis=1).mean():.4f}, PC={pc:.4f}, PE={pe:.4f}, XB={xb:.4f}"
    )

    centers_z = pd.DataFrame(res["centers"], columns=COLUMNS)
    centers_cs2 = pd.DataFrame(res["centers"] * col_std + col_mean, columns=COLUMNS)
    centers_cs2["count"] = np.bincount(labels, minlength=k)
    centers_cs2["own_count"] = np.bincount(labels[own_mask], minlength=k)
    centers_cs2["winrate_%"] = df_all.groupby(labels)["won_match"].mean().reindex(range(k)).to_numpy() * 100

    print("\n--- Centroidy (z-score) ---")
    print(centers_z.round(2))
    print("\n--- Centroidy (jednostki CS2) + liczebność + winrate ---")
    print(centers_cs2.round(2))
    print("\n--- Rozkład broni w klastrach (%) ---")
    print((pd.crosstab(labels, df_all["dominant_weapon_category"], normalize="index") * 100).round(1))
