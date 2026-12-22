import pathlib
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
from sklearn.decomposition import PCA
from app.fuzzy.fcm import fuzzy_c_means

DATA_DIR = pathlib.Path(__file__).resolve().parent.parent / "data" / "processed"
COLUMNS = ["adr", "kast", "entry_success", "utility_damage", "clutch_winrate", "flash_assists", "headshot_percent"]
K = 8
M = 1.15
MAX_ITER = 300
SEED = 42
ROLE_NAMES = {0:"Clutch Closer", 1:"Opening / Space-Creator", 2:"Aim-only / Eco-Pistol", 3:"Star Carry / Hard Entry", 4:"Low-Impact / Struggling", 5:"Flash Support", 6:"Utility / Nade Specialist", 7:"Passive Anchor / Trader"}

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

res = fuzzy_c_means(X_scaled, n_clusters=K, m=M, max_iter=MAX_ITER, seed=SEED)

pca = PCA(n_components=3, random_state=SEED)
X_pca = pca.fit_transform(X_scaled)
centers_pca = pca.transform(res["centers"])
print(pca.explained_variance_ratio_)
print(pca.explained_variance_ratio_.cumsum())

loadings = pd.DataFrame(pca.components_.T, index=COLUMNS, columns=["PC1", "PC2", "PC3"])
print(loadings.round(3))

def save_pca_plot(x_idx, y_idx, filename):
    fig, ax = plt.subplots(figsize=(10, 7))
    cmap = plt.get_cmap("tab10")
    for cluster_id in range(K):
        mask = res["labels"] == cluster_id
        ax.scatter(X_pca[mask, x_idx], X_pca[mask, y_idx], color=cmap(cluster_id), s=10, alpha=0.4,
                   label=f"{cluster_id}: {ROLE_NAMES[cluster_id]}")
    ax.scatter(centers_pca[:, x_idx], centers_pca[:, y_idx], c="black", marker="X", s=160, edgecolors="white",
               label="Centroidy FCM", zorder=5)
    ax.set_xlabel(f"PC{x_idx + 1} ({pca.explained_variance_ratio_[x_idx] * 100:.1f}%)")
    ax.set_ylabel(f"PC{y_idx + 1} ({pca.explained_variance_ratio_[y_idx] * 100:.1f}%)")
    ax.set_title(f"FCM (k={K}, m={M}) - PC{x_idx + 1} vs PC{y_idx + 1}")
    ax.legend(loc="best", markerscale=1.2, fontsize=8, frameon=True)
    ax.grid(alpha=0.2)
    plt.tight_layout()
    fig.savefig(DATA_DIR / filename, dpi=400)
    plt.close(fig)

save_pca_plot(0, 1, "fcm_pca_2d_k8.png")
save_pca_plot(0, 2, "fcm_pca_pc1_pc3_k8.png")
save_pca_plot(1, 2, "fcm_pca_pc2_pc3_k8.png")