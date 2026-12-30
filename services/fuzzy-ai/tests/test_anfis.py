import numpy as np
import pytest

from app.fuzzy.anfis import (
    _build_rule_grid,
    fit_anfis,
    format_rules,
    predict_anfis,
)


def test_build_rule_grid_dynamic_count():
    grid_m2 = _build_rule_grid(n_features=4, num_mf=2)
    grid_m3 = _build_rule_grid(n_features=4, num_mf=3)
    assert grid_m2.shape == (16, 4)
    assert grid_m3.shape == (81, 4)


def test_anfis_output_shape_and_finite():
    rng = np.random.default_rng(42)
    X = rng.normal(size=(40, 2))
    y = X[:, 0] + X[:, 1] + rng.normal(scale=0.05, size=40)

    model = fit_anfis(X, y, num_mf=2, epochs=5, lr=0.05, l2_lambda=0.01)
    preds = predict_anfis(model, X)

    assert preds.shape == (40,)
    assert np.all(np.isfinite(preds))


def test_anfis_learns_nonlinear_target():
    rng = np.random.default_rng(42)
    X = rng.uniform(-2.0, 2.0, size=(80, 2))
    y = np.sin(X[:, 0]) + 0.5 * X[:, 0] * X[:, 1]

    model = fit_anfis(X, y, num_mf=2, epochs=25, lr=0.05, l2_lambda=0.01)

    assert model["best_mse"] < model["loss_history"][0]
    assert model["loss_history"][-1] < model["loss_history"][0]


def test_anfis_sigmas_stay_positive():
    rng = np.random.default_rng(42)
    X = rng.normal(size=(50, 2))
    y = np.cos(X[:, 0]) - X[:, 1]

    model = fit_anfis(X, y, num_mf=2, epochs=15, lr=0.05, l2_lambda=0.01, min_sigma=0.1)

    assert np.all(model["sigmas"] >= 0.1)


def test_anfis_predict_clip_range():
    rng = np.random.default_rng(42)
    X = rng.normal(size=(40, 2))
    y = 2.0 * X[:, 0] - 2.0 * X[:, 1]

    model = fit_anfis(X, y, num_mf=2, epochs=5, lr=0.05, l2_lambda=0.01)
    preds = predict_anfis(model, X, clip_range=(0.0, 1.0))

    assert np.all((preds >= 0.0) & (preds <= 1.0))


def test_format_rules_returns_expected_lines():
    rng = np.random.default_rng(42)
    X = rng.normal(size=(40, 2))
    y = X[:, 0] - 0.5 * X[:, 1]

    model = fit_anfis(X, y, num_mf=2, epochs=5, lr=0.05, l2_lambda=0.01)
    lines = format_rules(model, feature_names=["x0", "x1"], max_rules=4)

    assert len(lines) == 4
    assert "THEN" in lines[0]


def test_predict_anfis_validates_shape_and_finite():
    rng = np.random.default_rng(42)
    X = rng.normal(size=(20, 2))
    y = X[:, 0] - X[:, 1]
    model = fit_anfis(X, y, num_mf=2, epochs=2, lr=0.05, l2_lambda=0.01)

    with pytest.raises(ValueError):
        predict_anfis(model, np.array([1.0, 2.0]))
    with pytest.raises(ValueError):
        predict_anfis(model, np.array([[1.0, 2.0, 3.0]]))
    with pytest.raises(ValueError):
        predict_anfis(model, np.array([[1.0, np.nan]]))


def test_format_rules_validates_feature_names_length():
    rng = np.random.default_rng(42)
    X = rng.normal(size=(20, 2))
    y = X[:, 0] + X[:, 1]
    model = fit_anfis(X, y, num_mf=2, epochs=2, lr=0.05, l2_lambda=0.01)

    with pytest.raises(ValueError):
        format_rules(model, feature_names=["only_one"])


def test_normalized_firing_no_underflow_on_extreme_inputs():
    from app.fuzzy.anfis import _compute_normalized_firing

    rule_grid = _build_rule_grid(n_features=2, num_mf=2)
    centers = np.array([[-1.0, 1.0], [-1.0, 1.0]])
    sigmas = np.array([[1.0, 1.0], [1.0, 1.0]])
    extreme_x = np.array([[100.0, -100.0]])

    _mu, _firing, w_bar = _compute_normalized_firing(extreme_x, centers, sigmas, rule_grid)

    assert np.all(np.isfinite(w_bar))
    assert np.isclose(w_bar.sum(axis=1)[0], 1.0, atol=1e-9)
    assert w_bar.max() > 0.99
