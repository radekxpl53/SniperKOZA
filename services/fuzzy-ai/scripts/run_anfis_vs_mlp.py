import pathlib
import sys
import time

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import pandas as pd
from sklearn.metrics import mean_absolute_error, r2_score, root_mean_squared_error
from sklearn.model_selection import GroupKFold
from sklearn.neural_network import MLPRegressor

ROOT_DIR = pathlib.Path(__file__).resolve().parent.parent
if str(ROOT_DIR) not in sys.path:
    sys.path.insert(0, str(ROOT_DIR))

from app.fuzzy.anfis import fit_anfis, format_rules, predict_anfis
from app.fuzzy.fcm import fuzzy_c_means

PROC_DIR = ROOT_DIR / "data" / "processed"
FEATURES = ["adr_avg", "kast_avg", "adr_std", "assists_per_round"]
FCM_FEATURES = [
    "adr",
    "kast",
    "entry_success",
    "utility_damage",
    "clutch_winrate",
    "flash_assists",
    "headshot_percent",
]
TARGET = "round_win_share"
GROUP_COL = "group_id"
MIN_TOTAL_ROUNDS = 10
N_SPLITS = 5
NUM_MF = 2
EPOCHS = 20
LR = 0.05
L2_LAMBDA = 1e-2
SEED = 42
FCM_K = 8
FCM_M = 1.15
FCM_MAX_ITER = 300
DATASETS = [
    ("csds", "anfis_squads_csds.csv"),
    ("own", "anfis_squads_own.csv"),
    ("archive2", "anfis_squads_archive2.csv"),
]


def scale_inside_fold(
    X_train: np.ndarray,
    X_val: np.ndarray,
) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    mean = X_train.mean(axis=0)
    std = X_train.std(axis=0, ddof=0)
    std = np.where(std == 0.0, 1.0, std)
    X_train_sc = (X_train - mean) / std
    X_val_sc = (X_val - mean) / std
    return X_train_sc, X_val_sc, mean, std


def compute_metrics(y_true: np.ndarray, y_pred: np.ndarray) -> dict[str, float]:
    return {
        "rmse": float(root_mean_squared_error(y_true, y_pred)),
        "mae": float(mean_absolute_error(y_true, y_pred)),
        "r2": float(r2_score(y_true, y_pred)),
    }


def evaluate_dataset(name: str, df: pd.DataFrame) -> tuple[pd.DataFrame, dict | None]:
    X = df[FEATURES].to_numpy(dtype=float)
    y = df[TARGET].to_numpy(dtype=float)
    groups = df[GROUP_COL].to_numpy()

    gkf = GroupKFold(n_splits=N_SPLITS)
    fold_rows: list[dict] = []
    saved_model: dict | None = None

    for fold_idx, (train_idx, val_idx) in enumerate(gkf.split(X, y, groups)):
        X_train, X_val = X[train_idx], X[val_idx]
        y_train, y_val = y[train_idx], y[val_idx]
        X_train_sc, X_val_sc, _mean, _std = scale_inside_fold(X_train, X_val)

        t0 = time.perf_counter()
        anfis_model = fit_anfis(
            X_train_sc,
            y_train,
            num_mf=NUM_MF,
            epochs=EPOCHS,
            lr=LR,
            l2_lambda=L2_LAMBDA,
        )
        anfis_pred = predict_anfis(anfis_model, X_val_sc, clip_range=(0.0, 1.0))
        anfis_time = time.perf_counter() - t0
        anfis_metrics = compute_metrics(y_val, anfis_pred)
        fold_rows.append(
            {
                "dataset": name,
                "model": "ANFIS",
                "fold": fold_idx,
                "time_s": anfis_time,
                **anfis_metrics,
            }
        )

        if fold_idx == 0:
            saved_model = anfis_model

        t0 = time.perf_counter()
        mlp = MLPRegressor(
            hidden_layer_sizes=(16, 8),
            activation="relu",
            solver="adam",
            max_iter=500,
            random_state=SEED + fold_idx,
            early_stopping=len(X_train_sc) >= 100,
        )
        mlp.fit(X_train_sc, y_train)
        mlp_pred = np.clip(a=mlp.predict(X_val_sc), a_min=0.0, a_max=1.0)
        mlp_time = time.perf_counter() - t0
        mlp_metrics = compute_metrics(y_val, mlp_pred)
        fold_rows.append(
            {
                "dataset": name,
                "model": "MLP",
                "fold": fold_idx,
                "time_s": mlp_time,
                **mlp_metrics,
            }
        )

    return pd.DataFrame(fold_rows), saved_model


def evaluate_cross_domain(
    df_train: pd.DataFrame,
    df_test: pd.DataFrame,
) -> tuple[pd.DataFrame, dict, np.ndarray, np.ndarray]:
    X_train = df_train[FEATURES].to_numpy(dtype=float)
    y_train = df_train[TARGET].to_numpy(dtype=float)
    X_test = df_test[FEATURES].to_numpy(dtype=float)
    y_test = df_test[TARGET].to_numpy(dtype=float)

    X_train_sc, X_test_sc, mean, std = scale_inside_fold(X_train, X_test)

    t0 = time.perf_counter()
    anfis_model = fit_anfis(
        X_train_sc,
        y_train,
        num_mf=NUM_MF,
        epochs=EPOCHS,
        lr=LR,
        l2_lambda=L2_LAMBDA,
    )
    anfis_pred = predict_anfis(anfis_model, X_test_sc, clip_range=(0.0, 1.0))
    anfis_time = time.perf_counter() - t0
    anfis_metrics = compute_metrics(y_test, anfis_pred)

    t0 = time.perf_counter()
    mlp = MLPRegressor(
        hidden_layer_sizes=(16, 8),
        activation="relu",
        solver="adam",
        max_iter=500,
        random_state=SEED,
        early_stopping=True,
    )
    mlp.fit(X_train_sc, y_train)
    mlp_pred = np.clip(a=mlp.predict(X_test_sc), a_min=0.0, a_max=1.0)
    mlp_time = time.perf_counter() - t0
    mlp_metrics = compute_metrics(y_test, mlp_pred)

    rows = [
        {
            "dataset": "archive2->own",
            "model": "ANFIS",
            "fold": -1,
            "time_s": anfis_time,
            **anfis_metrics,
        },
        {
            "dataset": "archive2->own",
            "model": "MLP",
            "fold": -1,
            "time_s": mlp_time,
            **mlp_metrics,
        },
    ]
    return pd.DataFrame(rows), anfis_model, mean, std


def save_loss_curve(model: dict, out_path: pathlib.Path) -> None:
    epochs_axis = list(range(1, len(model["loss_history"]) + 1))
    first_mse = model["loss_history"][0]
    last_mse = model["loss_history"][-1]
    fig, ax = plt.subplots(figsize=(8, 5))
    ax.plot(epochs_axis, model["loss_history"], marker="o")
    ax.set_title(
        f"ANFIS (TSK) - krzywa bledu MSE (csds, fold 0)\n"
        f"LSE startuje w epoce 1 blisko minimum: {first_mse:.6f} -> {last_mse:.6f}",
        fontsize=11,
    )
    ax.set_xlabel("Epoka")
    ax.set_ylabel("MSE")
    ax.grid(True, alpha=0.3)
    fig.tight_layout()
    fig.savefig(out_path, dpi=150)
    plt.close(fig)


def save_mf_before_after(model: dict, out_path: pathlib.Path) -> None:
    x_grid = np.linspace(-3.0, 3.0, 300)
    fig, axes = plt.subplots(2, 2, figsize=(12, 8))
    axes_flat = axes.ravel()

    init_centers = model["init_centers"]
    init_sigmas = model["init_sigmas"]
    centers = model["centers"]
    sigmas = model["sigmas"]

    for j, feat in enumerate(FEATURES):
        ax = axes_flat[j]
        for k in range(model["num_mf"]):
            y_init = np.exp(-((x_grid - init_centers[j, k]) ** 2) / (2.0 * init_sigmas[j, k] ** 2))
            y_final = np.exp(-((x_grid - centers[j, k]) ** 2) / (2.0 * sigmas[j, k] ** 2))
            ax.plot(x_grid, y_init, linestyle="--", alpha=0.7, label=f"MF{k} przed")
            ax.plot(x_grid, y_final, linestyle="-", label=f"MF{k} po")
        ax.set_title(feat)
        ax.set_xlabel("z-score")
        ax.set_ylabel("mu")
        ax.set_ylim(-0.05, 1.05)
        ax.grid(True, alpha=0.3)
        ax.legend(fontsize=8)

    fig.suptitle("Funkcje przynaleznosci Gaussa przed i po uczeniu ANFIS (csds, fold 0)")
    fig.tight_layout()
    fig.savefig(out_path, dpi=150)
    plt.close(fig)


def infer_fcm_role_names(centers_z: np.ndarray) -> list[str]:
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
            top_feat = max(z, key=lambda k: abs(z[k]))
            names.append(f"Flex ({top_feat})")
    return names


def save_serving_bundles(anfis_model: dict, anfis_mean: np.ndarray, anfis_std: np.ndarray) -> None:
    np.savez(
        PROC_DIR / "anfis_bundle_archive2.npz",
        centers=anfis_model["centers"],
        sigmas=anfis_model["sigmas"],
        theta=anfis_model["theta"],
        rule_grid=anfis_model["rule_grid"],
        mean=anfis_mean,
        std=anfis_std,
        features=np.asarray(FEATURES),
    )

    df_csds = pd.read_csv(PROC_DIR / "csds_cs2_players_clean.csv")
    df_own = pd.read_csv(PROC_DIR / "own_cs2_matches.csv")
    df_own = df_own[df_own["is_5v5"] == True].copy()
    df_all = pd.concat([df_csds[FCM_FEATURES], df_own[FCM_FEATURES]], ignore_index=True)

    X_fcm = df_all[FCM_FEATURES].to_numpy(dtype=float)
    fcm_mean = X_fcm.mean(axis=0)
    fcm_std = X_fcm.std(axis=0, ddof=0)
    fcm_std = np.where(fcm_std == 0.0, 1.0, fcm_std)
    X_fcm_sc = (X_fcm - fcm_mean) / fcm_std

    fcm_res = fuzzy_c_means(
        X_fcm_sc,
        n_clusters=FCM_K,
        m=FCM_M,
        max_iter=FCM_MAX_ITER,
        seed=SEED,
    )
    role_names = infer_fcm_role_names(fcm_res["centers"])
    np.savez(
        PROC_DIR / "fcm_bundle_k8.npz",
        centers=fcm_res["centers"],
        mean=fcm_mean,
        std=fcm_std,
        m=np.asarray([FCM_M], dtype=float),
        features=np.asarray(FCM_FEATURES),
        role_names=np.asarray(role_names),
    )


def main() -> None:
    loaded: dict[str, pd.DataFrame] = {}
    all_folds: list[pd.DataFrame] = []
    csds_model: dict | None = None

    for name, filename in DATASETS:
        df_raw = pd.read_csv(PROC_DIR / filename)
        df = df_raw[df_raw["total_rounds"] >= MIN_TOTAL_ROUNDS].copy()
        dropped = len(df_raw) - len(df)
        if dropped > 0:
            print(f"Filtered out {dropped} invalid rows from {name} (total_rounds < {MIN_TOTAL_ROUNDS})")
        loaded[name] = df
        print(f"Running {name} ({len(df)} rows)...")
        fold_df, saved_model = evaluate_dataset(name, df)
        all_folds.append(fold_df)
        if name == "csds":
            csds_model = saved_model

    cross_df, archive2_model, archive2_mean, archive2_std = evaluate_cross_domain(
        loaded["archive2"],
        loaded["own"],
    )

    folds_df = pd.concat(all_folds, ignore_index=True)
    folds_with_cross = pd.concat([folds_df, cross_df], ignore_index=True)
    folds_with_cross.to_csv(PROC_DIR / "anfis_vs_mlp_folds.csv", index=False)

    summary_df = (
        folds_df.groupby(["dataset", "model"], as_index=False)
        .agg(
            rmse_mean=("rmse", "mean"),
            rmse_std=("rmse", "std"),
            mae_mean=("mae", "mean"),
            mae_std=("mae", "std"),
            r2_mean=("r2", "mean"),
            r2_std=("r2", "std"),
            time_s_mean=("time_s", "mean"),
            time_s_std=("time_s", "std"),
        )
    )
    summary_df.to_csv(PROC_DIR / "anfis_vs_mlp_summary.csv", index=False)

    if csds_model is not None:
        save_loss_curve(csds_model, PROC_DIR / "anfis_loss_curve.png")
        save_mf_before_after(csds_model, PROC_DIR / "anfis_mf_before_after.png")
        rules = format_rules(csds_model, feature_names=FEATURES, max_rules=16)
        (PROC_DIR / "anfis_rules_csds.txt").write_text("\n".join(rules) + "\n", encoding="utf-8")

    save_serving_bundles(archive2_model, archive2_mean, archive2_std)

    print("\n=== SUMMARY (5-fold GroupKFold) ===")
    print(summary_df.round(4).to_string(index=False))
    print("\n=== CROSS-DOMAIN (archive2 -> own) ===")
    print(cross_df[["dataset", "model", "rmse", "mae", "r2", "time_s"]].round(4).to_string(index=False))
    if csds_model is not None:
        print("\n=== SAMPLE TSK RULES (csds, fold 0) ===")
        for line in format_rules(csds_model, feature_names=FEATURES, max_rules=4):
            print(line)


if __name__ == "__main__":
    main()
