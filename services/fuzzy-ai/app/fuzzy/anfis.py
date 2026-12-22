from itertools import product

import numpy as np

DEFAULT_NUM_MF = 2
DEFAULT_EPOCHS = 50
DEFAULT_LR = 0.01
DEFAULT_L2_LAMBDA = 0.001
DEFAULT_EPSILON = 1e-12
DEFAULT_MIN_SIGMA = 0.1
DEFAULT_SEED = 42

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
    firing = np.ones((n_samples, n_rules), dtype=float)

    for j in range(n_features):
        mf_idx = rule_grid[:,j]
        mu_j = mu[:, j, mf_idx]
        firing = firing * mu_j

    firing_sum = firing.sum(axis=1, keepdims=True)
    w_bar = firing / (firing_sum + epsilon)

    return (mu, firing, w_bar)

def _build_design_matrix(X_arr:np.ndarray, w_bar: np.ndarray) -> np.ndarray:
    n_samples = X_arr.shape[0]
    n_features = X_arr.shape[1]

    n_rules = w_bar.shape[1]

    ones_col = np.ones((n_samples, 1), dtype=float)

    X_aug = np.hstack((X_arr, ones_col))

    weighted = w_bar[:,:,np.newaxis] / X_aug[:, np.newaxis,:]

    return weighted.reshape(n_samples, (n_rules / n_features + 1))