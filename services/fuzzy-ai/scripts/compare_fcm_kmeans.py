import pathlib
import time
import numpy as np
import pandas as pd
from sklearn.cluster import KMeans
from sklearn.metrics import silhouette_score, adjusted_rand_score
from app.fuzzy.fcm import fuzzy_c_means, partition_coefficient, partition_entropy, xie_beni_index

DATA_DIR = pathlib.Path(__file__).resolve().parent.parent / "data" / "processed"
COLUMNS = ["adr", "kast", "entry_success", "utility_damage", "clutch_winrate", "flash_assists", "headshot_percent"]
K_VALUES = [2, 3, 4, 5, 6, 7, 8]
M_VALUES = [1.15, 1.25, 1.35]
SEEDS = [0, 1, 2, 3, 4]
MAX_ITER = 300

df1 = pd.read_csv(DATA_DIR / "csds_cs2_players_clean.csv")
df2 = pd.read_csv(DATA_DIR / "own_cs2_matches.csv")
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

def compute_wcss(X, labels, centers):
    assigned = centers[labels]
    return float(((X - assigned)**2).sum())

def mean_pairwise_ari(labels_list):
    scores = []
    for i in range(len(labels_list)):
        for j in range(i+1, len(labels_list)):
            scores.append(adjusted_rand_score(labels_list[i], labels_list[j]))
    return float(np.mean(scores))

rows = []
for k in K_VALUES:
    km_labels = []
    km_times = []
    km_first = None
    for seed in SEEDS:
        t0 = time.perf_counter()
        km = KMeans(n_clusters=k, n_init=1, random_state=seed)
        km.fit(X_scaled)
        km_times.append((time.perf_counter() - t0)* 1000.0)
        km_labels.append(km.labels_)
        if km_first is None:
            km_first = km
    sil = silhouette_score(X_scaled, km_first.labels_, sample_size=2000, random_state=42)
    min_cluster = int(np.bincount(km_first.labels_, minlength=k).min())
    stability_ari = mean_pairwise_ari(km_labels)
    rows.append({
        "method":"K-Means",
        "k":k,
        "m":None,
        "time_ms":float(np.mean(km_times)),
        "wcss":float(km_first.inertia_),
        "silhouette":float(sil),
        "stability_ari":stability_ari,
        "min_cluster":min_cluster,
        "n_iter":int(km_first.n_iter_),
        "pc":None,
        "pe":None,
        "xb":None
    })
    for m in M_VALUES:
        fcm_labels = []
        fcm_times = []
        fcm_first = None
        for seed in SEEDS:
            t0 = time.perf_counter()
            res = fuzzy_c_means(X_scaled, n_clusters=k, m=m, max_iter=MAX_ITER, seed=seed)
            fcm_times.append((time.perf_counter() - t0)* 1000.0)
            fcm_labels.append(res["labels"])
            if fcm_first is None:
                fcm_first = res
        wcss = compute_wcss(X_scaled, fcm_first["labels"], fcm_first["centers"])
        sil = silhouette_score(X_scaled, fcm_first["labels"], sample_size=2000, random_state=42)
        pc = partition_coefficient(fcm_first["membership"])
        pe = partition_entropy(fcm_first["membership"])
        xb = xie_beni_index(X_scaled, fcm_first["membership"], fcm_first["centers"], m)
        stability_ari = mean_pairwise_ari(fcm_labels)
        fcm_min_cluster = np.bincount(fcm_first["labels"], minlength=k).min()
        rows.append({
            "method": f"FCM(m={m})",
            "k": k,
            "m": m,
            "time_ms": float(np.mean(fcm_times)),
            "wcss": wcss,
            "silhouette": float(sil),
            "stability_ari": stability_ari,
            "min_cluster": fcm_min_cluster,
            "n_iter": fcm_first["n_iter"],
            "pc": pc,
            "pe": pe,
            "xb": xb
        })

    print(f"done k={k}")

results_df = pd.DataFrame(rows)
pd.set_option("display.max_columns", 25)
pd.set_option("display.width", 180)

print(results_df.round(4))
results_df.to_csv(DATA_DIR / "fcm_vs_kmeans_clean.csv", index=False)
