from pathlib import Path

import numpy as np

from app.fuzzy.anfis import (
    _build_design_matrix,
    _compute_normalized_firing,
    _predict_from_params,
    format_rules,
)
from app.fuzzy.fcm import _compute_distances, _update_membership

PROC_DIR = Path(__file__).resolve().parent.parent.parent / "data" / "processed"
ANFIS_BUNDLE_PATH = PROC_DIR / "anfis_bundle_archive2.npz"
FCM_BUNDLE_PATH = PROC_DIR / "fcm_bundle_k8.npz"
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
