import numpy as np
import pytest

from app.fuzzy.fcm import (
    _update_centers,
    _update_membership,
    fuzzy_c_means,
    partition_coefficient,
    partition_entropy,
    xie_beni_index,
)

SAMPLE_X = np.asarray(
    [
        [0.0, 0.1],
        [0.1, 0.0],
        [0.1, 0.1],
        [10.0, 10.1],
        [10.1, 10.0],
        [10.1, 10.1],
    ],
    dtype=float,
)


def test_membership_rows_sum_to_one_and_in_unit_interval():
    res = fuzzy_c_means(SAMPLE_X, n_clusters=2, m=2.0, seed=42)
    U = res["membership"]

    row_sums = U.sum(axis=1)
    assert np.allclose(row_sums, np.ones_like(row_sums), atol=1e-12)
    assert np.all(U >= 0.0)
    assert np.all(U <= 1.0)


def test_objective_history_is_non_increasing():
    res = fuzzy_c_means(SAMPLE_X, n_clusters=2, m=2.0, seed=42)
    history = res["objective_history"]

    assert len(history) >= 1
    assert np.all(np.diff(history) <= 1e-9)


def test_update_membership_zero_distance_singularities():
    distances = np.asarray([[0.0, 2.0], [0.0, 0.0]], dtype=float)
    U = _update_membership(distances, m=2.0)

    expected = np.asarray([[1.0, 0.0], [0.5, 0.5]], dtype=float)
    assert np.allclose(U, expected, atol=1e-12)


def test_update_centers_raises_on_empty_cluster():
    X = np.asarray([[0.0, 0.0], [1.0, 1.0]], dtype=float)
    U = np.asarray([[1.0, 0.0], [1.0, 0.0]], dtype=float)

    with pytest.raises(ValueError):
        _update_centers(X, U, m=2.0)


def test_seed_determinism():
    res1 = fuzzy_c_means(SAMPLE_X, n_clusters=2, m=2.0, seed=123)
    res2 = fuzzy_c_means(SAMPLE_X, n_clusters=2, m=2.0, seed=123)

    assert np.allclose(res1["centers"], res2["centers"], atol=1e-12)
    assert np.allclose(res1["membership"], res2["membership"], atol=1e-12)


def test_higher_m_increases_fuzziness():
    res_sharp = fuzzy_c_means(SAMPLE_X, n_clusters=2, m=1.3, seed=42)
    res_fuzzy = fuzzy_c_means(SAMPLE_X, n_clusters=2, m=2.5, seed=42)

    pc_sharp = partition_coefficient(res_sharp["membership"])
    pc_fuzzy = partition_coefficient(res_fuzzy["membership"])
    pe_sharp = partition_entropy(res_sharp["membership"])
    pe_fuzzy = partition_entropy(res_fuzzy["membership"])

    assert pc_fuzzy < pc_sharp
    assert pe_fuzzy > pe_sharp


def test_validity_indices_accept_python_lists():
    X_list = [[0.0, 0.0], [10.0, 10.0]]
    U_list = [[0.9, 0.1], [0.1, 0.9]]
    centers_list = [[0.0, 0.0], [10.0, 10.0]]

    pc = partition_coefficient(U_list)
    pe = partition_entropy(U_list)
    xb = xie_beni_index(X_list, U_list, centers_list, m=2.0)

    assert np.isfinite(pc) and 0.0 <= pc <= 1.0
    assert np.isfinite(pe) and pe >= 0.0
    assert np.isfinite(xb) and xb >= 0.0
