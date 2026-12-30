import { RefreshCw } from "lucide-react";
import { useEffect, useState, type FormEvent } from "react";
import { PcaScatterChart } from "../components/charts/PcaScatterChart";
import { ActionButton } from "../components/ui/ActionButton";
import { AppForm } from "../components/ui/AppForm";
import { useAsyncAction } from "../hooks/useAsyncAction";
import {
  fetchResearchSummary,
  predictResearchSynergy,
  runResearchFcmPca
} from "../services/matchesApi";
import type {
  FuzzySynergyResponse,
  ResearchFcmPcaResponse,
  ResearchSummaryResponse
} from "../types/matches";

function fmt(val: string | number | null | undefined, digits = 4): string {
  if (val === null || val === undefined || val === "") return "—";
  if (typeof val === "number") return Number.isFinite(val) ? val.toFixed(digits) : "—";
  return String(val);
}

function SynergyGauge({ score }: { score: number }) {
  const clamped = Math.max(0, Math.min(1, score));
  const pct = clamped * 100;
  const radius = 58;
  const circumference = 2 * Math.PI * radius;
  const strokeDashoffset = circumference * (1 - clamped);
  const strokeColor = clamped >= 0.58 ? "#3fb950" : clamped >= 0.42 ? "#e0a243" : "#f85149";

  return (
    <div className="relative flex items-center justify-center">
      <svg viewBox="0 0 144 144" className="h-36 w-36 -rotate-90">
        <circle
          cx="72"
          cy="72"
          r={radius}
          fill="none"
          stroke="currentColor"
          strokeWidth="8"
          className="text-slate-200 dark:text-[#1e2631]"
        />
        <circle
          cx="72"
          cy="72"
          r={radius}
          fill="none"
          stroke={strokeColor}
          strokeWidth="8"
          strokeLinecap="butt"
          strokeDasharray={circumference}
          strokeDashoffset={strokeDashoffset}
          className="transition-all duration-500"
        />
      </svg>
      <div className="absolute flex flex-col items-center text-center">
        <span className="text-2xl font-bold tabular-nums text-slate-900 dark:text-white">
          {pct.toFixed(1)}%
        </span>
        <span className="text-[10px] font-medium tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
          Win Share
        </span>
      </div>
    </div>
  );
}

export function ResearchLabPage() {
  const [summary, setSummary] = useState<ResearchSummaryResponse | null>(null);
  const [pcaResult, setPcaResult] = useState<ResearchFcmPcaResponse | null>(null);
  const [k, setK] = useState(8);
  const [m, setM] = useState(1.15);
  const [dataset, setDataset] = useState("csds_clean+own");
  const [showAllRules, setShowAllRules] = useState(false);

  const [adrAvg, setAdrAvg] = useState("82.5");
  const [kastAvg, setKastAvg] = useState("74.0");
  const [adrStd, setAdrStd] = useState("14.2");
  const [assistsPerRound, setAssistsPerRound] = useState("0.24");
  const [synergyValidationError, setSynergyValidationError] = useState<string | null>(null);
  const [synergyResult, setSynergyResult] = useState<FuzzySynergyResponse | null>(null);

  const summaryAction = useAsyncAction(async () => {
    const data = await fetchResearchSummary();
    setSummary(data);
  });

  const pcaAction = useAsyncAction(async (params: { k: number; m: number; dataset: string }) => {
    const data = await runResearchFcmPca({ ...params, maxPoints: 1000 });
    setPcaResult(data);
  });

  const synergyAction = useAsyncAction(async () => {
    const data = await predictResearchSynergy({
      adrAvg: Number(adrAvg),
      kastAvg: Number(kastAvg),
      adrStd: Number(adrStd),
      assistsPerRound: Number(assistsPerRound)
    });
    setSynergyResult(data);
  });

  useEffect(() => {
    const timer = window.setTimeout(() => {
      void pcaAction.execute({ k, m, dataset });
    }, 350);
    return () => window.clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [k, m, dataset]);

  useEffect(() => {
    void summaryAction.execute();
    void synergyAction.execute();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const handleSynergySubmit = (e: FormEvent) => {
    e.preventDefault();
    setSynergyValidationError(null);
    const a = Number(adrAvg);
    const ka = Number(kastAvg);
    const s = Number(adrStd);
    const as = Number(assistsPerRound);
    if ([a, ka, s, as].some((v) => !Number.isFinite(v))) {
      setSynergyValidationError("All 4 squad features must be valid numbers.");
      return;
    }
    if (a < 0 || s < 0 || as < 0) {
      setSynergyValidationError("adrAvg, adrStd, and assistsPerRound must be non-negative.");
      return;
    }
    if (ka < 0 || ka > 100) {
      setSynergyValidationError("kastAvg must be between 0 and 100.");
      return;
    }
    if (as > 5) {
      setSynergyValidationError(
        "assistsPerRound must be between 0 and 5 (typical CS2 squad value: 0.15–0.45)."
      );
      return;
    }
    void synergyAction.execute();
  };

  const visibleRules = summary
    ? showAllRules
      ? summary.anfisRulesCsds
      : summary.anfisRulesCsds.slice(0, 4)
    : [];

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 pb-4 dark:border-[#1e2631]">
        <div>
          <h1 className="text-xl font-bold tracking-tight text-slate-900 dark:text-white">
            Fuzzy AI Lab
          </h1>
          <p className="text-xs text-slate-500 dark:text-[#8b949e]">
            ANFIS (TSK) synergy inference, Bezdek FCM clustering, PCA projection, and 5-fold GroupKFold benchmarks
          </p>
        </div>
        <ActionButton
          variant="secondary"
          isPending={summaryAction.isPending}
          onClick={() => void summaryAction.execute()}
          className="rounded-md py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#161b22] dark:hover:bg-[#1f2630]"
        >
          <RefreshCw className="h-3.5 w-3.5" />
          Refresh
        </ActionButton>
      </div>

      {(summaryAction.errorMessage || pcaAction.errorMessage || synergyAction.errorMessage || synergyValidationError) && (
        <div className="rounded-md border border-[#f85149]/40 bg-[#f85149]/10 px-3.5 py-2 text-xs font-medium text-rose-700 dark:text-[#f85149]">
          {synergyValidationError ??
            synergyAction.errorMessage ??
            pcaAction.errorMessage ??
            summaryAction.errorMessage}
        </div>
      )}

      {/* ANFIS Synergy Predictor */}
      <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
        <div className="mb-4 flex items-center justify-between">
          <h2 className="text-xs font-bold tracking-wider text-slate-600 uppercase dark:text-[#c9d1d9]">
            ANFIS (TSK) Squad Synergy Predictor
          </h2>
          <span
            title={synergyResult?.modelName ?? "anfis-tsk-archive2"}
            className="text-[11px] font-medium text-slate-500 dark:text-[#8b949e]"
          >
            TSK 5-Layer Model
          </span>
        </div>

        <div className="grid gap-5 lg:grid-cols-12">
          <div className="flex flex-col items-center justify-center rounded-md border border-slate-200 bg-slate-50 p-4 lg:col-span-3 dark:border-[#1e2631] dark:bg-[#0d1117]">
            <SynergyGauge score={synergyResult?.predictedRoundWinShare ?? 0.5} />
          </div>

          <div className="space-y-4 lg:col-span-9">
            <AppForm onSubmit={handleSynergySubmit} className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-5 lg:items-end">
              {[
                ["Avg ADR", adrAvg, setAdrAvg, "0.1"],
                ["Avg KAST (%)", kastAvg, setKastAvg, "0.1"],
                ["ADR Spread", adrStd, setAdrStd, "0.1"],
                ["Assists / Round", assistsPerRound, setAssistsPerRound, "0.01"]
              ].map(([label, val, setter, step]) => (
                <label key={label as string}>
                  <span className="mb-1 block text-[11px] font-medium text-slate-500 dark:text-[#8b949e]">
                    {label as string}
                  </span>
                  <input
                    type="number"
                    step={step as string}
                    value={val as string}
                    onChange={(e) => (setter as (v: string) => void)(e.target.value)}
                    className="w-full rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-semibold tabular-nums dark:border-[#2a3340] dark:bg-[#0d1117]"
                  />
                </label>
              ))}
              <ActionButton
                type="submit"
                variant="amber"
                isPending={synergyAction.isPending}
                className="rounded-md py-1.5 text-xs"
              >
                Predict
              </ActionButton>
            </AppForm>

            {synergyResult && (
              <div className="space-y-1.5">
                <div className="text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
                  Top 3 Active TSK Rules
                </div>
                {synergyResult.topRules.map((rule, idx) => (
                  <div
                    key={idx}
                    className="rounded-md border border-slate-200 bg-slate-50 px-3 py-2 font-mono text-[11px] leading-relaxed text-slate-700 dark:border-[#1e2631] dark:bg-[#0d1117] dark:text-[#c9d1d9]"
                  >
                    {rule}
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      </section>

      {/* Interactive FCM + PCA Lab */}
      <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <h2 className="text-xs font-bold tracking-wider text-slate-600 uppercase dark:text-[#c9d1d9]">
            FCM Clustering &amp; PCA Projection
          </h2>

          {pcaResult && (
            <div className="flex items-center gap-1.5 text-[11px] font-medium text-slate-500 dark:text-[#8b949e]">
              <span
                className={`h-2 w-2 rounded-full ${
                  pcaResult.fromCache ? "bg-[#e0a243]" : "bg-[#3fb950]"
                }`}
              />
              <span>
                {pcaResult.fromCache ? "Redis cache hit" : `Computed in ${pcaResult.timeMs.toFixed(0)} ms`}
              </span>
            </div>
          )}
        </div>

        <div className="mb-4 grid gap-4 rounded-md border border-slate-200 bg-slate-50 p-3.5 md:grid-cols-12 md:items-end dark:border-[#1e2631] dark:bg-[#0d1117]">
          <div className="md:col-span-4">
            <div className="mb-1 flex justify-between text-xs">
              <span className="text-slate-600 dark:text-[#8b949e]">Clusters (k)</span>
              <strong className="tabular-nums text-[#e0a243]">{k}</strong>
            </div>
            <input
              type="range"
              min={2}
              max={10}
              step={1}
              value={k}
              onChange={(e) => setK(Number(e.target.value))}
              className="w-full accent-[#e0a243]"
            />
          </div>

          <div className="md:col-span-4">
            <div className="mb-1 flex justify-between text-xs">
              <span className="text-slate-600 dark:text-[#8b949e]">Fuzzifier (m)</span>
              <strong className="tabular-nums text-[#7db6eb]">{m.toFixed(2)}</strong>
            </div>
            <input
              type="range"
              min={1.05}
              max={1.5}
              step={0.05}
              value={m}
              onChange={(e) => setM(Number(e.target.value))}
              className="w-full accent-[#5b9bd5]"
            />
          </div>

          <label className="md:col-span-2">
            <span className="mb-1 block text-[11px] font-medium text-slate-500 dark:text-[#8b949e]">
              Dataset
            </span>
            <select
              value={dataset}
              onChange={(e) => setDataset(e.target.value)}
              className="w-full rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs dark:border-[#2a3340] dark:bg-[#11161d]"
            >
              <option value="csds_clean+own">CS2 Public + Team</option>
              <option value="csds_clean">CS2 Public Benchmark</option>
              <option value="own">Own 5v5 Scrims</option>
            </select>
          </label>

          <div className="md:col-span-2">
            <ActionButton
              isPending={pcaAction.isPending}
              onClick={() => void pcaAction.execute({ k, m, dataset })}
              className="w-full rounded-md py-1.5 text-xs"
            >
              Run FCM
            </ActionButton>
          </div>
        </div>

        {pcaResult ? (
          <div className="space-y-4">
            <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3 lg:grid-cols-6">
              {[
                ["PC ↑", pcaResult.pc.toFixed(4)],
                ["PE ↓", pcaResult.pe.toFixed(4)],
                ["Xie-Beni ↓", pcaResult.xb.toFixed(4)],
                ["Silhouette ↑", pcaResult.silhouette.toFixed(4)],
                ["WCSS ↓", pcaResult.wcss.toFixed(1)],
                ["Min Cluster", String(pcaResult.minCluster)]
              ].map(([label, val]) => (
                <div
                  key={label}
                  className="rounded-md border border-slate-200 bg-slate-50 p-3 dark:border-[#1e2631] dark:bg-[#0d1117]"
                >
                  <div className="text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
                    {label}
                  </div>
                  <div className="mt-1 text-lg font-bold tabular-nums text-slate-900 dark:text-white">
                    {val}
                  </div>
                </div>
              ))}
            </div>

            <PcaScatterChart
              points={pcaResult.points}
              centroids={pcaResult.centroids}
              evr={pcaResult.evr}
            />

            <div className="rounded-md border border-slate-200 bg-slate-50 p-3.5 dark:border-[#1e2631] dark:bg-[#0d1117]">
              <div className="mb-3 flex flex-wrap items-center justify-between gap-2 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:text-[#8b949e]">
                <span>PCA Feature Loadings (Impact per Component)</span>
                <div className="flex gap-3 text-[10px] normal-case">
                  <span className="inline-flex items-center gap-1 text-amber-700 dark:text-[#e0a243]">
                    <span className="h-2 w-2 rounded-sm bg-[#e0a243]" /> Positive
                  </span>
                  <span className="inline-flex items-center gap-1 text-sky-700 dark:text-[#5b9bd5]">
                    <span className="h-2 w-2 rounded-sm bg-[#5b9bd5]" /> Negative
                  </span>
                </div>
              </div>
              <div className="grid gap-3 md:grid-cols-3">
                {[0, 1, 2].map((pcIdx) => (
                  <div key={pcIdx} className="space-y-2 rounded border border-slate-200 bg-white p-3 dark:border-[#1e2631] dark:bg-[#11161d]">
                    <div className="text-[11px] font-bold text-slate-800 dark:text-white">
                      PC{pcIdx + 1}{" "}
                      <span className="font-normal text-slate-400">
                        ({((pcaResult.evr[pcIdx] ?? 0) * 100).toFixed(1)}% variance)
                      </span>
                    </div>
                    {Object.entries(pcaResult.loadings).map(([feat, vals]) => {
                      const v = vals[pcIdx] ?? 0;
                      const pos = v >= 0;
                      const pct = Math.min(100, Math.abs(v) * 100);
                      return (
                        <div key={feat} className="text-[10px]">
                          <div className="mb-0.5 flex justify-between">
                            <span className="font-medium text-slate-600 dark:text-[#c9d1d9]">
                              {feat.replace(/_/g, " ")}
                            </span>
                            <span className={`font-bold tabular-nums ${pos ? "text-amber-700 dark:text-[#e0a243]" : "text-sky-700 dark:text-[#7db6eb]"}`}>
                              {pos ? `+${v.toFixed(2)}` : v.toFixed(2)}
                            </span>
                          </div>
                          <div className="h-1.5 w-full overflow-hidden rounded-full bg-slate-100 dark:bg-[#1a222d]">
                            <div
                              className={`h-full rounded-full ${pos ? "bg-[#e0a243]" : "bg-[#5b9bd5]"}`}
                              style={{ width: `${Math.max(3, pct)}%` }}
                            />
                          </div>
                        </div>
                      );
                    })}
                  </div>
                ))}
              </div>
            </div>
          </div>
        ) : (
          <div className="py-12 text-center text-xs text-slate-500 dark:text-[#8b949e]">
            {pcaAction.isPending ? "Running FCM + PCA..." : "Run FCM to render projection."}
          </div>
        )}
      </section>

      {/* Benchmarks */}
      {summary && (
        <div className="grid gap-5 xl:grid-cols-2">
          <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
            <h2 className="mb-3 text-xs font-bold tracking-wider text-slate-600 uppercase dark:text-[#c9d1d9]">
              ANFIS (TSK) vs MLPRegressor (5-fold GroupKFold)
            </h2>
            <div className="overflow-x-auto rounded-md border border-slate-200 dark:border-[#1e2631]">
              <table className="w-full text-left text-xs">
                <thead className="border-b border-slate-200 bg-slate-50 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:border-[#1e2631] dark:bg-[#0d1117] dark:text-[#8b949e]">
                  <tr>
                    <th className="px-3 py-2">Dataset</th>
                    <th className="px-3 py-2">Model</th>
                    <th className="px-3 py-2 text-right">RMSE</th>
                    <th className="px-3 py-2 text-right">MAE</th>
                    <th className="px-3 py-2 text-right">R²</th>
                    <th className="px-3 py-2 text-right">Time [s]</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 dark:divide-[#1a2029]">
                  {summary.anfisVsMlpSummary.map((row, idx) => (
                    <tr
                      key={idx}
                      className={row.model === "ANFIS" ? "bg-[#e0a243]/8" : ""}
                    >
                      <td className="px-3 py-2 font-medium">{fmt(row.dataset)}</td>
                      <td className="px-3 py-2 font-bold">{fmt(row.model)}</td>
                      <td className="px-3 py-2 text-right tabular-nums">
                        {fmt(row.rmse_mean)} ± {fmt(row.rmse_std)}
                      </td>
                      <td className="px-3 py-2 text-right tabular-nums">{fmt(row.mae_mean)}</td>
                      <td className={`px-3 py-2 text-right font-bold tabular-nums ${row.model === "ANFIS" ? "text-[#e0a243]" : ""}`}>
                        {fmt(row.r2_mean)}
                      </td>
                      <td className="px-3 py-2 text-right tabular-nums">{fmt(row.time_s_mean, 3)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>

          <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
            <h2 className="mb-3 text-xs font-bold tracking-wider text-slate-600 uppercase dark:text-[#c9d1d9]">
              FCM vs K-Means (5-seed Stability)
            </h2>
            <div className="max-h-72 overflow-auto rounded-md border border-slate-200 dark:border-[#1e2631]">
              <table className="w-full text-left text-xs">
                <thead className="sticky top-0 border-b border-slate-200 bg-slate-50 text-[10px] font-semibold tracking-wider text-slate-500 uppercase dark:border-[#1e2631] dark:bg-[#0d1117] dark:text-[#8b949e]">
                  <tr>
                    <th className="px-3 py-2">Method</th>
                    <th className="px-3 py-2 text-right">k</th>
                    <th className="px-3 py-2 text-right">ARI</th>
                    <th className="px-3 py-2 text-right">Sil</th>
                    <th className="px-3 py-2 text-right">XB</th>
                    <th className="px-3 py-2 text-right">Min</th>
                    <th className="px-3 py-2 text-right">ms</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 dark:divide-[#1a2029]">
                  {summary.fcmVsKmeans.map((row, idx) => (
                    <tr key={idx}>
                      <td className="px-3 py-1.5 font-medium">{fmt(row.method)}</td>
                      <td className="px-3 py-1.5 text-right tabular-nums">{fmt(row.k, 0)}</td>
                      <td className="px-3 py-1.5 text-right font-semibold tabular-nums text-[#3fb950]">
                        {fmt(row.stability_ari, 3)}
                      </td>
                      <td className="px-3 py-1.5 text-right tabular-nums">{fmt(row.silhouette, 3)}</td>
                      <td className="px-3 py-1.5 text-right tabular-nums">{fmt(row.xb, 3)}</td>
                      <td className="px-3 py-1.5 text-right tabular-nums">{fmt(row.min_cluster, 0)}</td>
                      <td className="px-3 py-1.5 text-right tabular-nums">{fmt(row.time_ms, 0)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      )}

      {summary && summary.anfisRulesCsds.length > 0 && (
        <section className="rounded-lg border border-slate-200 bg-white p-4 dark:border-[#1e2631] dark:bg-[#11161d]">
          <div className="mb-3 flex items-center justify-between">
            <h2 className="text-xs font-bold tracking-wider text-slate-600 uppercase dark:text-[#c9d1d9]">
              ANFIS TSK Rules (csds, fold 0 &mdash; {summary.anfisRulesCsds.length})
            </h2>
            <ActionButton
              variant="secondary"
              onClick={() => setShowAllRules((prev) => !prev)}
              className="rounded-md py-1 text-xs dark:border-[#2a3340] dark:bg-[#161b22]"
            >
              {showAllRules ? "Show 4" : `Show all ${summary.anfisRulesCsds.length}`}
            </ActionButton>
          </div>
          <div className="grid gap-1.5">
            {visibleRules.map((line, idx) => (
              <div
                key={idx}
                className="rounded-md border border-slate-200 bg-slate-50 px-3 py-1.5 font-mono text-[11px] text-slate-700 dark:border-[#1e2631] dark:bg-[#0d1117] dark:text-[#c9d1d9]"
              >
                {line}
              </div>
            ))}
          </div>
        </section>
      )}
    </div>
  );
}
