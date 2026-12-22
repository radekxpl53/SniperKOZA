import pathlib
import pandas as pd
import numpy as np
from sklearn.metrics import silhouette_score

from app.fuzzy.fcm import fuzzy_c_means, partition_coefficient, partition_entropy, xie_beni_index

CSV_PATH = pathlib.Path(__file__).resolve().parent.parent / "data" / "processed"
COLUMNS = ["adr", "kast", "entry_success", "utility_damage", "clutch_winrate", "flash_assists", "headshot_percent"]
K_VALUES = [2, 3, 4, 5, 6, 7, 8]
M_VALUES = [1.05, 1.15, 1.25, 1.35, 1.5, 1.75, 2.0]
MAX_ITER = 300
SEED = 42

df1 = pd.read_csv(CSV_PATH / "csds_cs2_players_clean.csv")
df2 = pd.read_csv(CSV_PATH / "own_cs2_matches.csv")
df2_only5v5 = df2["is_5v5"] == True
df2 = df2[df2_only5v5].copy()
df1["source"] = "csds"
df2["source"] = "own"

df_csds_sub = df1[COLUMNS + ["source", "dominant_weapon_category"]]
df_own_sub = df2[COLUMNS + ["source", "dominant_weapon_category"]]

df_all = pd.concat([df_csds_sub, df_own_sub], ignore_index=True)

if len(df_all) == 0 or df_all[COLUMNS].isna().any().any(): raise ValueError("Błąd przy łączeniu datasetów")

X = df_all[COLUMNS].to_numpy(dtype=float)

col_mean = X.mean(axis=0)
col_std = X.std(axis=0)

if np.any(col_std == 0): raise ValueError("Nie można dzielić przez 0")

X_scaled = (X - col_mean) / col_std

rows = []
for k in K_VALUES:
    for m in M_VALUES:
        res = fuzzy_c_means(X_scaled, n_clusters=k, m=m, max_iter=MAX_ITER, seed=SEED)
        pc = partition_coefficient(res["membership"])
        pe = partition_entropy(res["membership"])
        xb = xie_beni_index(X_scaled, res["membership"], res["centers"], m)
        sil = silhouette_score(X_scaled, res["labels"], sample_size=2000, random_state=SEED)
        counts = np.bincount(res["labels"], minlength=k)
        min_cluster = int(counts.min())
        max_mem = float(res["membership"].max(axis=1).mean())
        result = {
            "k":k,
            "m":m,
            "n_iter":res["n_iter"],
            "converged":res["converged"],
            "min_cluster":min_cluster,
            "max_mem":max_mem,
            "pc":pc,
            "pe":pe,
            "xb":xb,
            "silhouette":float(sil)
        }
        print(result)
        rows.append(result)
        result = None

results_df = pd.DataFrame(rows)
pd.set_option("display.max_rows", 1000)
pd.set_option("display.width", 160)
print(f"długość df_all: {len(df_all)}")
print(f"wynik:          {results_df.round(4)}")

results_df.to_csv(CSV_PATH / "fcm_scan_7feat.csv", index=False)