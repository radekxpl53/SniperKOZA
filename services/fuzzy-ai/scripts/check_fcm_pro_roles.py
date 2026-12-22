import pathlib
import numpy as np
import pandas as pd
from sklearn.cluster import KMeans
from sklearn.metrics import adjusted_rand_score, silhouette_score
from app.fuzzy.fcm import fuzzy_c_means, partition_coefficient, partition_entropy, xie_beni_index

CSV_PATH = pathlib.Path(__file__).resolve().parent.parent / "data" / "raw" / "archive (3)" / "data" / "cs2_playstyle_roles_2024.csv"
M= 1.24
MAX_ITER = 300
SEED = 42

CONFIG = [
    {"name":"T-side","label_col": "role_t", "features": ["tapd_t", "oap_t", "podt_t", "pokt_t", "adnt_rank_t", "adat_rank_t"], "k": 4},
    {"name":"CT-side","label_col": "role_ct", "features": ["tapd_ct", "oap_ct", "podt_ct", "pokt_ct", "adnt_rank_ct", "adat_rank_ct"], "k": 4},
    {"name":"Overall","label_col": "role_overall", "features": ["tapd_overall", "oap_overall", "podt_overall", "pokt_overall", "adnt_rank_overall", "adat_rank_overall"], "k": 5}]

df = pd.read_csv(CSV_PATH)

for cfg in CONFIG:
    name = cfg["name"]
    feats = cfg["features"]
    label_col = cfg["label_col"]
    k = cfg["k"]

    sub = df.dropna(subset=feats + [label_col]).copy()
    sub = sub[sub[label_col] != "Fill"].copy()

    X = sub[feats].to_numpy(dtype=float)

    col_mean = X.mean(axis=0)
    col_std = X.std(axis=0)

    if np.any(col_std == 0): raise ValueError("Nie można dzielić przez 0")

    X_scaled = (X - col_mean) / col_std

    y_true = sub[label_col]

    res = fuzzy_c_means(X_scaled, n_clusters=k, m=M, max_iter=MAX_ITER, seed=SEED)
    km = KMeans(n_clusters=k, n_init=10, random_state=SEED).fit(X_scaled)

    print(f"name:                   {cfg["name"]}")
    print(f"players:                {len(sub)}")
    print(f"k:                      {k}")
    print(30*"="+"FCM"+30*"=")
    print(f"ARI:                    {adjusted_rand_score(y_true, res["labels"])}")
    print(f"Silhouette:             {silhouette_score(X_scaled, res["labels"])}")
    print(f"PC:                     {partition_coefficient(res["membership"])}")
    print(f"PE:                     {partition_entropy(res["membership"])}")
    print(f"XB:                     {xie_beni_index(X_scaled, res["membership"], res["centers"], m=M)}")
    print(f"AVG membership:         {res["membership"].max(axis=1).mean()}")
    print(30 * "=" + "K-Means" + 30 * "=")
    print(f"ARI:                    {adjusted_rand_score(y_true, km.labels_)}")
    print(f"Silhouette:             {silhouette_score(X_scaled, km.labels_)}")
    print(f"Clasters vs True:       {pd.crosstab(res["labels"], y_true)}")
    print(30*"="+"TEST"+30*"=")
    sub["max_mem"] = res["membership"].max(axis=1)
    print(f"Flex/Mixed:             {sub.groupby(label_col)["max_mem"].mean().round(3)}")

