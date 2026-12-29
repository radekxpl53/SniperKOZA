import numpy as np

def _validate_inputs(X, n_clusters, m, max_iter, tol):
    float_matrix = np.asarray(X, dtype=float)
    if float_matrix.ndim != 2: raise ValueError("ndim tablicy musi być równy 2. Podano wektor lub obiekt trójwymiarowy")
    n_samples, n_features = float_matrix.shape
    if n_samples <= 0 or n_features <=0: raise ValueError("tablica nie może mieć 0 kolumn/wierszy")
    if not np.all(np.isfinite(float_matrix)): raise ValueError("w tabeli jest Nan lub inf")
    if n_clusters < 2 or n_clusters >= n_samples: raise ValueError("liczba klastrów jest mniejsza niż 2 albo co najmniej równa liczbie graczy")
    if m <= 1.0: raise ValueError("zakres wykładnika rozmycia musi być ostro większy od 1.0")
    if max_iter < 1 or tol <= 0.0: raise ValueError("max_iter musi być co najmniej 1, a tol musi być dodatnie")
    return float_matrix

def _init_membership(n_samples, n_clusters, seed = None):
    random_gen = np.random.default_rng(seed)
    numbers = random_gen.uniform(1e-6, 1.0, (n_samples, n_clusters))
    row_sum = numbers.sum(axis=1, keepdims=True)
    return numbers/row_sum

def _update_centers(X, U, m):
    um = U**m
    um_T = um.T
    numerator  = um_T @ X
    um_sum = um.sum(axis=0, keepdims=True)
    weights = um_sum.T

    if np.any(weights <= 0.0) : raise ValueError("powstał pusty/zdegenerowany klaster")

    return numerator/weights

def _compute_distances(X, centers):
    X = X[:,np.newaxis,:]
    centers = centers[np.newaxis,:,:]
    diff = X - centers
    diff **= 2
    diff_sum = diff.sum(axis=2)
    return np.sqrt(diff_sum)

def _update_membership(distances, m, zero_tol=1e-12):
    power = 2.0 / (m -1.0)
    new_U = np.zeros_like(distances, dtype=float)
    zero_mask = distances <= zero_tol
    has_zero = np.any(zero_mask, axis=1)
    normal_mask = ~has_zero

    if np.any(normal_mask):
        d_norm = distances[normal_mask]
        d_min = d_norm.min(axis=1, keepdims=True)
        scaled = d_norm / d_min
        inv = scaled ** (-power)
        new_U[normal_mask] = inv / inv.sum(axis=1, keepdims=True)

    if np.any(has_zero):
        z = zero_mask[has_zero].astype(float)
        new_U[has_zero] = z / z.sum(axis = 1, keepdims=True)
    return new_U

def _objective_function(U, distances, m):
    um = U**m
    distances_pow = distances ** 2
    um_distances = um*distances_pow
    return float(um_distances.sum())

def fuzzy_c_means(X, n_clusters, m=2.0, max_iter=100, tol=1e-5, seed=None):
    X_arr = _validate_inputs(X, n_clusters, m, max_iter, tol)
    n_samples = X_arr.shape[0]
    U = _init_membership(n_samples, n_clusters, seed)
    history = []
    centers = None
    diff = np.inf
    n_iter = 0

    for iteration in range (1, max_iter + 1):
        n_iter = iteration
        centers = _update_centers(X_arr, U, m)
        distances = _compute_distances(X_arr, centers)
        obj = _objective_function(U, distances, m)
        history.append(obj)
        new_U = _update_membership(distances, m)
        diff = float(np.max(np.abs(new_U - U)))
        U = new_U
        if diff < tol: break

    return {
        "centers":centers,
        "membership":U,
        "labels":U.argmax(axis=1),
        "objective_history":history,
        "n_iter":n_iter,
        "converged":bool(diff < tol)
    }

def partition_coefficient(U):
    U_float = np.asarray(U, dtype=float)
    U_float_2 = U_float**2
    U_float_2_sum = U_float_2.sum()
    return float(U_float_2_sum / U_float.shape[0])

def partition_entropy(U):
    U_float = np.asarray(U, dtype=float)
    positive = U_float > 0.0
    sigmy = np.sum(U_float[positive] * np.log(U_float[positive]))
    return float((-1)*sigmy / U_float.shape[0])

def xie_beni_index(X, U, centers, m):
    X_float = np.asarray(X, dtype=float)
    U_float = np.asarray(U, dtype=float)
    centers_float = np.asarray(centers, dtype=float)
    distances = _compute_distances(X_float, centers_float)
    numerator = _objective_function(U_float, distances, m)

    kxk = _compute_distances(centers_float, centers_float)
    kxk_2 = kxk**2
    np.fill_diagonal(kxk_2, np.inf)
    min_sq_dist = float(kxk_2.min())
    if min_sq_dist <= 0.0: return float("inf")

    return float(numerator / (U_float.shape[0] * min_sq_dist))


if __name__ == "__main__":
    X = np.asarray([[0.0, 0.1], [0.1, 0.0], [0.1, 0.1], [10.0, 10.1], [10.1, 10.0], [10.1, 10.1]], dtype=float)
    res = fuzzy_c_means(X, n_clusters=2, m=2.0, seed=42)
    print(res)
    print(f"PC: {partition_coefficient(res["membership"])}")
    print(f"PE: {partition_entropy(res["membership"])}")
    print(f"XB: {xie_beni_index(X, res["membership"], res["centers"], 2.0)}")