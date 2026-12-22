import pathlib
import pandas as pd
import numpy as np
from app.fuzzy.fcm import fuzzy_c_means

CSV_PATH = pathlib.Path(__file__).resolve().parent.parent / "data" / "processed" / "csds_cs2_players_clean.csv"
COLUMNS = ["adr", "kast", "entry_success", "utility_damage", "clutch_winrate", "flash_assists", "headshot_percent"]
N_CLUSTERS = 4
M = 1.3
SEED = 42


df = pd.read_csv(CSV_PATH)
X = df[COLUMNS].to_numpy(dtype=float)

col_min = X.min(axis=0)
col_mean = X.mean(axis=0)
col_std = X.std(axis=0)
col_max = X.max(axis=0)
X0 = (X==0).mean(axis=0)

if np.any(col_std == 0): raise ValueError("Nie można dzielić przez 0")
X_scaled = (X - col_mean) / col_std

np.set_printoptions(precision=2, suppress=True)

for i, name in enumerate(COLUMNS):
    print(5*"=" + name + 5*"=")
    print(col_min[i])
    print(col_mean[i])
    print(col_std[i])
    print(col_max[i])
    print(X0[i] * 100)

res_raw = fuzzy_c_means(X, n_clusters=N_CLUSTERS, m=M, max_iter=500, seed=SEED)
res_scaled = fuzzy_c_means(X_scaled, n_clusters=N_CLUSTERS, m=M, max_iter=500, seed=SEED)

print(5*"=" + "surowe" + 5*"=")
print(f"iteracja:           {res_raw["n_iter"]}")
print(f"converged:           {res_raw["converged"]}")
print(f"start:              {res_raw["objective_history"][0]}")
print(f"end:                {res_raw["objective_history"][-1]}")
print(f"clasters count:     {np.bincount(res_raw["labels"])}")
print(f"maksymalna przyn:   {res_raw["membership"].max(axis=1).mean()}")
print(f"centroids:          {res_raw["centers"]}")

print("\n\n\n")

print(5*"=" + "przeskalowane" + 5*"=")
print(f"iteracja:           {res_scaled["n_iter"]}")
print(f"converged:           {res_scaled["converged"]}")
print(f"start:              {res_scaled["objective_history"][0]}")
print(f"end:                {res_scaled["objective_history"][-1]}")
print(f"clasters count:     {np.bincount(res_scaled["labels"])}")
print(f"maksymalna przyn:   {res_scaled["membership"].max(axis=1).mean()}")
print(f"centroids:          {res_scaled["centers"]}")
print(f"scaled centroids:   {res_scaled["centers"] * col_std + col_mean}")


