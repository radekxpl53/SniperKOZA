import csv
from pathlib import Path
import time

import numpy as np

from app.fuzzy.anfis import (
    _build_design_matrix,
    _compute_normalized_firing,
    _predict_from_params,
    format_rules,
)
from app.fuzzy.fcm import (
    _compute_distances,
    _update_membership,
    fuzzy_c_means,
    partition_coefficient,
    partition_entropy,
    xie_beni_index,
)

PROC_DIR = Path(__file__).resolve().parent.parent.parent / "data" / "processed"
ANFIS_BUNDLE_PATH = PROC_DIR / "anfis_bundle_archive2.npz"
FCM_BUNDLE_PATH = PROC_DIR / "fcm_bundle_k8.npz"
FCM_FEATURES = [
    "adr",
    "kast",
    "entry_success",
    "utility_damage",
    "clutch_winrate",
    "flash_assists",
    "headshot_percent",
]
FLEX_THRESHOLD = 0.60
WEAPON_STYLE_MAP = {
    "AWP": "AWPer",
    "Rifle": "Rifler",
    "Pistol": "Eco / Pistol Specialist",
    "SMG": "SMG / Aggressive",
    "Heavy": "Heavy / Close-Quarters",
}


class FuzzyServiceState:
    def __init__(self) -> None:
        self.anfis_model: dict | None = None
        self.anfis_mean: np.ndarray | None = None
        self.anfis_std: np.ndarray | None = None
        self.anfis_features: list[str] = []
        self.fcm_centers: np.ndarray | None = None
        self.fcm_mean: np.ndarray | None = None
        self.fcm_std: np.ndarray | None = None
        self.fcm_m: float = 1.15
        self.fcm_features: list[str] = []
        self.fcm_role_names: list[str] = []
        self._research_x_raw: np.ndarray | None = None
        self._research_sources: np.ndarray | None = None

    def load(
        self,
        anfis_path: Path = ANFIS_BUNDLE_PATH,
        fcm_path: Path = FCM_BUNDLE_PATH,
    ) -> None:
        if anfis_path.exists():
            data = np.load(anfis_path, allow_pickle=False)
            rule_grid = data["rule_grid"]
            self.anfis_model = {
                "centers": data["centers"],
                "sigmas": data["sigmas"],
                "theta": data["theta"],
                "rule_grid": rule_grid,
                "num_mf": int(data["centers"].shape[1]),
                "n_features": int(data["centers"].shape[0]),
                "n_rules": int(rule_grid.shape[0]),
            }
            self.anfis_mean = data["mean"]
            self.anfis_std = np.where(data["std"] == 0.0, 1.0, data["std"])
            self.anfis_features = [str(x) for x in data["features"].tolist()]

        if fcm_path.exists():
            data = np.load(fcm_path, allow_pickle=False)
            self.fcm_centers = data["centers"]
            self.fcm_mean = data["mean"]
            self.fcm_std = np.where(data["std"] == 0.0, 1.0, data["std"])
            self.fcm_m = float(data["m"][0])
            self.fcm_features = [str(x) for x in data["features"].tolist()]
            self.fcm_role_names = [str(x) for x in data["role_names"].tolist()]

    def predict_synergy(self, values: list[float], top_k: int = 3) -> tuple[float, list[str], str]:
        if self.anfis_model is None or self.anfis_mean is None or self.anfis_std is None:
            raise RuntimeError("ANFIS model bundle is not loaded.")

        x_raw = np.asarray([values], dtype=float)
        x_scaled = (x_raw - self.anfis_mean) / self.anfis_std

        _mu, _firing, w_bar = _compute_normalized_firing(
            X_arr=x_scaled,
            centers=self.anfis_model["centers"],
            sigmas=self.anfis_model["sigmas"],
            rule_grid=self.anfis_model["rule_grid"],
        )
        _A, x_aug = _build_design_matrix(X_arr=x_scaled, w_bar=w_bar)
        y_pred, _rule_outputs = _predict_from_params(
            X_aug=x_aug,
            w_bar=w_bar,
            theta=self.anfis_model["theta"],
        )
        score = float(np.clip(a=y_pred[0], a_min=0.0, a_max=1.0))

        all_rules = format_rules(
            self.anfis_model,
            feature_names=self.anfis_features,
            max_rules=self.anfis_model["n_rules"],
        )
        weights = w_bar[0]
        top_indices = np.argsort(weights)[::-1][:top_k]
        top_rules = [f"[w={weights[idx]:.3f}] {all_rules[idx]}" for idx in top_indices]
        return score, top_rules, "anfis-tsk-archive2"

    def profile_player(
        self,
        values: list[float],
        dominant_weapon_category: str,
    ) -> tuple[dict[str, float], str, bool, str]:
        if self.fcm_centers is None or self.fcm_mean is None or self.fcm_std is None:
            raise RuntimeError("FCM model bundle is not loaded.")

        x_raw = np.asarray([values], dtype=float)
        x_scaled = (x_raw - self.fcm_mean) / self.fcm_std
        distances = _compute_distances(x_scaled, self.fcm_centers)
        u_row = _update_membership(distances, self.fcm_m)[0]

        memberships = {
            role_name: round(float(u_row[idx]), 4)
            for idx, role_name in enumerate(self.fcm_role_names)
        }
        best_idx = int(np.argmax(u_row))
        dominant_role = self.fcm_role_names[best_idx]
        max_mem = float(u_row[best_idx])
        is_flex = max_mem < FLEX_THRESHOLD

        weapon_key = dominant_weapon_category.strip()
        weapon_style = WEAPON_STYLE_MAP.get(weapon_key, "Hybrid / Unknown")
        return memberships, dominant_role, is_flex, weapon_style

    def get_research_summary(self) -> dict[str, object]:
        def read_csv_rows(filename: str) -> list[dict[str, object]]:
            path = PROC_DIR / filename
            if not path.exists():
                return []
            rows: list[dict[str, object]] = []
            with path.open("r", encoding="utf-8", newline="") as handle:
                for raw in csv.DictReader(handle):
                    parsed: dict[str, object] = {}
                    for key, value in raw.items():
                        if value is None or value == "":
                            parsed[key] = None
                        else:
                            try:
                                parsed[key] = float(value)
                            except ValueError:
                                parsed[key] = value
                    rows.append(parsed)
            return rows

        rules_path = PROC_DIR / "anfis_rules_csds.txt"
        rules = (
            [line.strip() for line in rules_path.read_text(encoding="utf-8").splitlines() if line.strip()]
            if rules_path.exists()
            else []
        )

        return {
            "fcmVsKmeans": read_csv_rows("fcm_vs_kmeans_clean.csv"),
            "anfisVsMlpSummary": read_csv_rows("anfis_vs_mlp_summary.csv"),
            "anfisVsMlpFolds": read_csv_rows("anfis_vs_mlp_folds.csv"),
            "anfisRulesCsds": rules,
            "bundlesLoaded": {
                "anfisArchive2": self.anfis_model is not None,
                "fcmK8": self.fcm_centers is not None,
            },
        }

    def run_fcm_pca(self, k: int, m: float, dataset: str = "csds_clean+own", max_points: int = 1000) -> dict[str, object]:
        x_raw, sources = self._load_research_dataset(dataset)
        col_mean = x_raw.mean(axis=0)
        col_std = x_raw.std(axis=0, ddof=0)
        col_std = np.where(col_std == 0.0, 1.0, col_std)
        x_scaled = (x_raw - col_mean) / col_std

        t0 = time.perf_counter()
        res = fuzzy_c_means(x_scaled, n_clusters=k, m=m, max_iter=300, seed=42)
        elapsed_ms = (time.perf_counter() - t0) * 1000.0

        centers = res["centers"]
        u = res["membership"]
        labels = res["labels"]
        counts = np.bincount(labels, minlength=k)
        assigned = centers[labels]
        wcss = float(((x_scaled - assigned) ** 2).sum())
        pc = partition_coefficient(u)
        pe = partition_entropy(u)
        xb = xie_beni_index(x_scaled, u, centers, m)

        # PCA w czystym NumPy (macierz kowariancji + eigh)
        cov = np.cov(x_scaled, rowvar=False)
        eigvals, eigvecs = np.linalg.eigh(cov)
        order = np.argsort(eigvals)[::-1]
        eigvals = np.maximum(eigvals[order], 0.0)
        eigvecs = eigvecs[:, order]
        top3 = eigvecs[:, :3]
        evr_all = eigvals / max(float(eigvals.sum()), 1e-12)
        evr = [round(float(v), 4) for v in evr_all[:3]]

        proj = x_scaled @ top3
        centroids_proj = centers @ top3
        role_names = self._infer_role_names(centers)

        silhouette = 0.0
        try:
            from sklearn.metrics import silhouette_score

            silhouette = float(
                silhouette_score(
                    x_scaled,
                    labels,
                    sample_size=min(1500, len(x_scaled)),
                    random_state=42,
                )
            )
        except Exception:
            silhouette = 0.0

        rng = np.random.default_rng(42)
        sample_count = min(max_points, len(x_scaled))
        sample_idx = rng.choice(len(x_scaled), size=sample_count, replace=False) if sample_count < len(x_scaled) else np.arange(len(x_scaled))
        max_mems = u.max(axis=1)

        points = [
            {
                "pc1": round(float(proj[i, 0]), 4),
                "pc2": round(float(proj[i, 1]), 4),
                "pc3": round(float(proj[i, 2]), 4),
                "cluster": int(labels[i]),
                "maxMem": round(float(max_mems[i]), 4),
                "source": str(sources[i]),
            }
            for i in sample_idx
        ]

        centroids_payload = [
            {
                "cluster": idx,
                "roleName": role_names[idx],
                "count": int(counts[idx]),
                "pc1": round(float(centroids_proj[idx, 0]), 4),
                "pc2": round(float(centroids_proj[idx, 1]), 4),
                "pc3": round(float(centroids_proj[idx, 2]), 4),
            }
            for idx in range(k)
        ]

        loadings = {
            feat: [round(float(top3[j, pc_idx]), 4) for pc_idx in range(3)]
            for j, feat in enumerate(FCM_FEATURES)
        }

        return {
            "dataset": dataset,
            "k": k,
            "m": round(m, 4),
            "totalSamples": int(len(x_scaled)),
            "sampledPoints": int(len(points)),
            "nIter": int(res["n_iter"]),
            "converged": bool(res["converged"]),
            "timeMs": round(elapsed_ms, 2),
            "pc": round(pc, 4),
            "pe": round(pe, 4),
            "xb": round(xb, 4),
            "wcss": round(wcss, 2),
            "silhouette": round(silhouette, 4),
            "minCluster": int(counts.min()),
            "evr": evr,
            "features": list(FCM_FEATURES),
            "loadings": loadings,
            "points": points,
            "centroids": centroids_payload,
        }

    def _load_research_dataset(self, dataset: str) -> tuple[np.ndarray, np.ndarray]:
        normalized = dataset.strip().lower()
        if normalized not in {"csds_clean+own", "csds_clean", "own"}:
            raise ValueError("Dozwolone wartosci dataset: csds_clean+own, csds_clean, own.")

        if self._research_x_raw is None or self._research_sources is None:
            rows: list[list[float]] = []
            sources: list[str] = []

            csds_path = PROC_DIR / "csds_cs2_players_clean.csv"
            if csds_path.exists():
                with csds_path.open("r", encoding="utf-8", newline="") as handle:
                    for row in csv.DictReader(handle):
                        rows.append([float(row[col]) for col in FCM_FEATURES])
                        sources.append("csds")

            own_path = PROC_DIR / "own_cs2_matches.csv"
            if own_path.exists():
                with own_path.open("r", encoding="utf-8", newline="") as handle:
                    for row in csv.DictReader(handle):
                        if str(row.get("is_5v5", "")).strip().lower() == "true":
                            rows.append([float(row[col]) for col in FCM_FEATURES])
                            sources.append("own")

            if not rows:
                raise RuntimeError("Brak przetworzonych zbiorow CS2 w data/processed/.")

            self._research_x_raw = np.asarray(rows, dtype=float)
            self._research_sources = np.asarray(sources)

        if normalized == "csds_clean":
            mask = self._research_sources == "csds"
        elif normalized == "own":
            mask = self._research_sources == "own"
        else:
            mask = np.ones(len(self._research_sources), dtype=bool)

        x_sub = self._research_x_raw[mask]
        src_sub = self._research_sources[mask]
        if len(x_sub) == 0:
            raise RuntimeError(f"Wybrany zbior '{normalized}' jest pusty.")
        return x_sub, src_sub

    @staticmethod
    def _infer_role_names(centers_z: np.ndarray) -> list[str]:
        names: list[str] = []
        for row in centers_z:
            z = {col: float(row[idx]) for idx, col in enumerate(FCM_FEATURES)}
            if z["clutch_winrate"] >= 1.5:
                names.append("Clutch Closer")
            elif z["flash_assists"] >= 1.5:
                names.append("Flash Support")
            elif z["utility_damage"] >= 1.5:
                names.append("Utility Specialist")
            elif z["adr"] >= 0.8 and z["entry_success"] >= 0.5:
                names.append("Star Carry / Hard Entry")
            elif z["headshot_percent"] >= 0.8 and z["adr"] < 0.0:
                names.append("Aim-only / Eco-Pistol")
            elif z["adr"] <= -0.7 and z["kast"] <= -0.7:
                names.append("Low-Impact / Struggling")
            elif z["entry_success"] >= 0.35:
                names.append("Opening / Space-Creator")
            elif z["entry_success"] <= -0.4:
                names.append("Passive Anchor / Trader")
            else:
                top_feat = max(z, key=lambda key: abs(z[key]))
                names.append(f"Flex ({top_feat})")
        return names
