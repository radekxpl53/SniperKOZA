from itertools import product

import numpy as np

DEFAULT_NUM_MF = 2
DEFAULT_EPOCHS = 50
DEFAULT_LR = 0.01
DEFAULT_L2_LAMBDA = 0.001
DEFAULT_EPSILON = 1e-12
DEFAULT_MIN_SIGMA = 0.1

def _validate_anfis_inputs(X:np.ndarray, y:np.ndarray, num_mf:int = DEFAULT_NUM_MF, epochs:int = DEFAULT_EPOCHS, lr:float = DEFAULT_LR, l2_lambda:float = DEFAULT_L2_LAMBDA, min_sigma:float = DEFAULT_MIN_SIGMA):
    X_arr = np.asarray(X, dtype=float)
    if X_arr.ndim != 2: raise ValueError("Wymiary tablicy X muszą wynosić 2")

    n_samples = X_arr.shape[0]
    n_features = X_arr.shape[1]
    if n_samples <= 0 or n_features <= 0: raise ValueError("X nie może być puste")

    if not np.all(np.isfinite(X_arr)): raise ValueError("X zawiera NaN lub inf")

    y_arr = np.asarray(y, dtype=float)
    if y_arr.ndim != 1: raise ValueError("Wymiary tablicy y muszą wynosić 1")

    if y_arr.shape[0] != n_samples: raise ValueError("długość y musi być równa liczbie wierszy X")

    if not np.all(np.isfinite(y_arr)): raise ValueError("y zawiera NaN lub inf")

    if num_mf < 2: raise ValueError("num_mf musi być większe lub równe od 2")
    if epochs < 1: raise ValueError("epochs musi być większe lub równe od 1")
    if lr <= 0.0: raise  ValueError("lr musi być ostro dodatnie")
    if l2_lambda < 0.0: raise ValueError("l2_lambda nie może być ujemne")
    if min_sigma <= 0.0: raise ValueError("min_sigma musi być ostro dodatnie")

    return (X_arr, y_arr)

def _build_rule_grid(n_features:int, num_mf:int = DEFAULT_NUM_MF) -> np.ndarray:
    mf_indices = range(num_mf)
    combinations = list(product(mf_indices, repeat=n_features))
    return np.asarray(combinations, dtype=int)


def _init_premise_params(X_arr:np.ndarray, num_mf:int = DEFAULT_NUM_MF, min_sigma:float = DEFAULT_MIN_SIGMA) -> tuple[np.ndarray, np.ndarray]:
    n_features = X_arr.shape[1]
    centers = np.zeros((n_features, num_mf), dtype=float)
    sigmas = np.zeros((n_features, num_mf), dtype=float)
    quantile_levels = np.linspace(0.1, 0.9, num_mf)
    for j in range(n_features):
        col = X_arr[:,j]
        centers[j] = np.quantile(col, quantile_levels)
        spacing = float((centers[j][-1] - centers[j][0]) / (num_mf - 1))
        sigma_val = max(0.5*spacing, min_sigma)
        sigmas[j] = sigma_val

    return (centers, sigmas)

def _compute_normalized_firing(X_arr:np.ndarray, centers:np.ndarray, sigmas:np.ndarray, rule_grid:np.ndarray, epsilon:float = DEFAULT_EPSILON) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    n_samples = X_arr.shape[0]
    n_features = X_arr.shape[1]
    n_rules = rule_grid.shape[0]

    X_exp = X_arr[:,:,np.newaxis]
    centers_exp = centers[np.newaxis,:,:]
    sigmas_exp = sigmas[np.newaxis,:,:]

    diff = X_exp - centers_exp
    exponent = -(diff**2) / (2.0 * sigmas_exp**2)
    mu = np.exp(exponent)
    log_firing = np.zeros((n_samples, n_rules), dtype=float)

    for j in range(n_features):
        mf_idx = rule_grid[:, j]
        log_firing = log_firing + exponent[:, j, mf_idx]

    firing = np.exp(log_firing)
    shifted = log_firing - log_firing.max(axis=1, keepdims=True)
    exp_shifted = np.exp(shifted)
    w_bar = exp_shifted / (exp_shifted.sum(axis=1, keepdims=True) + epsilon)

    return (mu, firing, w_bar)

def _build_design_matrix(X_arr:np.ndarray, w_bar: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    n_samples = X_arr.shape[0]
    n_features = X_arr.shape[1]

    n_rules = w_bar.shape[1]

    ones_col = np.ones((n_samples, 1), dtype=float)

    X_aug = np.hstack((X_arr, ones_col))

    weighted = w_bar[:,:,np.newaxis] * X_aug[:, np.newaxis,:]

    A = weighted.reshape(n_samples, (n_rules * (n_features + 1)))

    return A, X_aug

def _solve_lse(A:np.ndarray, y_arr:np.ndarray, n_rules:int, n_features:int, l2_lambda:float = DEFAULT_L2_LAMBDA) -> np.ndarray:
    n_params = A.shape[1]
    ata = A.T @ A
    reg = np.eye(n_params, dtype=float) * l2_lambda
    aty = A.T @ y_arr
    theta_flat = np.linalg.solve(a=ata+reg, b=aty)
    return theta_flat.reshape(n_rules, n_features+1)

def _predict_from_params(X_aug:np.ndarray, w_bar:np.ndarray, theta:np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    rule_outputs = X_aug @ theta.T
    y_pred = (w_bar * rule_outputs).sum(axis=1)
    return y_pred, rule_outputs


def _backward_update(
    X_arr: np.ndarray,
    y_arr: np.ndarray,
    y_pred: np.ndarray,
    rule_outputs: np.ndarray,
    w_bar: np.ndarray,
    centers: np.ndarray,
    sigmas: np.ndarray,
    rule_grid: np.ndarray,
    lr: float = DEFAULT_LR,
    min_sigma: float = DEFAULT_MIN_SIGMA,
    grad_clip: float = 5.0,
) -> tuple[np.ndarray, np.ndarray]:

    n_samples, n_features = X_arr.shape
    n_rules = rule_grid.shape[0]

    dL_dy = 2.0 * (y_pred - y_arr) / n_samples
    dL_dy_col = dL_dy[:, np.newaxis]
    y_pred_col = y_pred[:, np.newaxis]

    dL_dlogw = dL_dy_col * (rule_outputs - y_pred_col) * w_bar

    grad_c = np.zeros_like(centers)
    grad_s = np.zeros_like(sigmas)

    for r in range(n_rules):
        g_r = dL_dlogw[:, r]
        for j in range(n_features):
            k = int(rule_grid[r, j])
            x_j = X_arr[:, j]
            diff = x_j - centers[j, k]
            s = sigmas[j, k]

            dlogmu_dc = diff / (s ** 2)
            dlogmu_ds = (diff ** 2) / (s ** 3)

            grad_c[j, k] += float(np.sum(g_r * dlogmu_dc))
            grad_s[j, k] += float(np.sum(g_r * dlogmu_ds))

    grad_c = np.clip(a=grad_c, a_min=-grad_clip, a_max=grad_clip)
    grad_s = np.clip(a=grad_s, a_min=-grad_clip, a_max=grad_clip)

    new_centers = centers - lr * grad_c
    new_sigmas = np.maximum(sigmas - lr * grad_s, min_sigma)

    return new_centers, new_sigmas


def fit_anfis(
    X: np.ndarray,
    y: np.ndarray,
    num_mf: int = DEFAULT_NUM_MF,
    epochs: int = DEFAULT_EPOCHS,
    lr: float = DEFAULT_LR,
    l2_lambda: float = DEFAULT_L2_LAMBDA,
    epsilon: float = DEFAULT_EPSILON,
    min_sigma: float = DEFAULT_MIN_SIGMA,
    grad_clip: float = 5.0,
) -> dict:

    X_arr, y_arr = _validate_anfis_inputs(
        X=X,
        y=y,
        num_mf=num_mf,
        epochs=epochs,
        lr=lr,
        l2_lambda=l2_lambda,
        min_sigma=min_sigma,
    )
    n_features = X_arr.shape[1]
    rule_grid = _build_rule_grid(n_features=n_features, num_mf=num_mf)
    n_rules = int(rule_grid.shape[0])

    centers, sigmas = _init_premise_params(X_arr=X_arr, num_mf=num_mf, min_sigma=min_sigma)
    init_centers = centers.copy()
    init_sigmas = sigmas.copy()

    loss_history: list[float] = []
    best_mse = float("inf")
    best_centers = centers.copy()
    best_sigmas = sigmas.copy()
    best_theta: np.ndarray | None = None

    for _epoch in range(epochs):
        _mu, _firing, w_bar = _compute_normalized_firing(
            X_arr=X_arr,
            centers=centers,
            sigmas=sigmas,
            rule_grid=rule_grid,
            epsilon=epsilon,
        )
        A, X_aug = _build_design_matrix(X_arr=X_arr, w_bar=w_bar)
        theta = _solve_lse(
            A=A,
            y_arr=y_arr,
            n_rules=n_rules,
            n_features=n_features,
            l2_lambda=l2_lambda,
        )
        y_pred, rule_outputs = _predict_from_params(X_aug=X_aug, w_bar=w_bar, theta=theta)

        mse = float(np.mean((y_pred - y_arr) ** 2))
        loss_history.append(mse)

        if mse < best_mse:
            best_mse = mse
            best_centers = centers.copy()
            best_sigmas = sigmas.copy()
            best_theta = theta.copy()

        centers, sigmas = _backward_update(
            X_arr=X_arr,
            y_arr=y_arr,
            y_pred=y_pred,
            rule_outputs=rule_outputs,
            w_bar=w_bar,
            centers=centers,
            sigmas=sigmas,
            rule_grid=rule_grid,
            lr=lr,
            min_sigma=min_sigma,
            grad_clip=grad_clip,
        )

    return {
        "centers": best_centers,
        "sigmas": best_sigmas,
        "theta": best_theta,
        "init_centers": init_centers,
        "init_sigmas": init_sigmas,
        "rule_grid": rule_grid,
        "loss_history": loss_history,
        "best_mse": best_mse,
        "num_mf": num_mf,
        "n_features": n_features,
        "n_rules": n_rules,
    }


def predict_anfis(
    model: dict,
    X: np.ndarray,
    epsilon: float = DEFAULT_EPSILON,
    clip_range: tuple[float, float] | None = None,
) -> np.ndarray:
    X_arr = np.asarray(X, dtype=float)
    if X_arr.ndim != 2:
        raise ValueError("Wymiary tablicy X muszą wynosić 2")
    if X_arr.shape[0] <= 0 or X_arr.shape[1] != model["n_features"]:
        raise ValueError(f"X musi mieć co najmniej 1 wiersz i {model['n_features']} kolumn")
    if not np.all(np.isfinite(X_arr)):
        raise ValueError("X zawiera NaN lub inf")

    centers = model["centers"]
    sigmas = model["sigmas"]
    theta = model["theta"]
    rule_grid = model["rule_grid"]

    _mu, _firing, w_bar = _compute_normalized_firing(
        X_arr=X_arr,
        centers=centers,
        sigmas=sigmas,
        rule_grid=rule_grid,
        epsilon=epsilon,
    )
    _A, X_aug = _build_design_matrix(X_arr=X_arr, w_bar=w_bar)
    y_pred, _rule_outputs = _predict_from_params(X_aug=X_aug, w_bar=w_bar, theta=theta)

    if clip_range is not None:
        y_pred = np.clip(a=y_pred, a_min=clip_range[0], a_max=clip_range[1])

    return y_pred


def format_rules(
    model: dict,
    feature_names: list[str],
    max_rules: int = 16,
) -> list[str]:
    if len(feature_names) != model["n_features"]:
        raise ValueError(f"feature_names musi mieć długość {model['n_features']}")

    rule_grid = model["rule_grid"]
    centers = model["centers"]
    sigmas = model["sigmas"]
    theta = model["theta"]

    n_rules_to_show = min(max_rules, int(rule_grid.shape[0]))
    lines: list[str] = []

    for r in range(n_rules_to_show):
        premise_parts: list[str] = []
        for j, name in enumerate(feature_names):
            k = int(rule_grid[r, j])
            c = centers[j, k]
            s = sigmas[j, k]
            premise_parts.append(f"{name} is MF{k}(c={c:.2f}, s={s:.2f})")

        coeffs = theta[r]
        term_parts = [f"{coeffs[j]:+.3f}*{name}" for j, name in enumerate(feature_names)]
        bias_part = f"{coeffs[-1]:+.3f}"

        premise_text = " AND ".join(premise_parts)
        conclusion_text = " ".join(term_parts) + f" {bias_part}"
        lines.append(f"R{r}: IF {premise_text} THEN y = {conclusion_text}")

    return lines
