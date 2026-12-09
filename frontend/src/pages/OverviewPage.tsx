import { useState, type FormEvent } from "react";
import { ActionButton } from "../components/ui/ActionButton";
import { AppForm } from "../components/ui/AppForm";
import { LoadingOverlay } from "../components/ui/LoadingOverlay";
import { useHttpError } from "../context/HttpErrorContext";
import { useTheme } from "../context/ThemeContext";
import { useAsyncAction } from "../hooks/useAsyncAction";
import type { HttpErrorStatus } from "../types/http";

const DEMO_HTTP_ERRORS: { status: HttpErrorStatus; title: string; detail: string }[] = [
  { status: 401, title: "Unauthorized", detail: "Missing or expired JWT access token." },
  { status: 403, title: "Forbidden", detail: "Only squad leaders can manage this resource." },
  { status: 404, title: "Not Found", detail: "The requested LFG post does not exist." },
  { status: 422, title: "Unprocessable Entity", detail: "Server validation rejected the payload." },
  { status: 500, title: "Internal Server Error", detail: "Unexpected failure in backend pipeline." }
];

export function OverviewPage() {
  const { theme, toggleTheme } = useTheme();
  const { reportHttpError } = useHttpError();

  const [nickname, setNickname] = useState("");
  const [targetRank, setTargetRank] = useState("15000");
  const [fuzzyWeight, setFuzzyWeight] = useState(2.0);
  const [onlyVerified, setOnlyVerified] = useState(true);
  const [matchDate, setMatchDate] = useState("2026-12-09");
  const [formFeedback, setFormFeedback] = useState<string | null>(null);
  const [submitCount, setSubmitCount] = useState(0);

  const asyncDemo = useAsyncAction(async (submittedName: string) => {
    await new Promise((resolve) => window.setTimeout(resolve, 1400));
    setSubmitCount((prev) => prev + 1);
    setFormFeedback(
      submittedName.trim()
        ? `Submitted "${submittedName.trim()}" with rank ${targetRank} and m=${fuzzyWeight.toFixed(2)}.`
        : "Submitted empty nickname intentionally (novalidate enabled) for server-side validation check."
    );
  });

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void asyncDemo.execute(nickname);
  };

  return (
    <div className="space-y-6">
      <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div>
            <h1 className="text-2xl font-bold tracking-tight">SniperKOZA SPA Foundation</h1>
            <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">
              Cross-cutting React 19 + Tailwind CSS shell with theme switching, HTTP error views,
              double-submit lock, and novalidate form support.
            </p>
          </div>
          <ActionButton variant="secondary" onClick={toggleTheme}>
            Active Theme: {theme === "dark" ? "Dark" : "Light"}
          </ActionButton>
        </div>
      </section>

      <div className="grid gap-6 lg:grid-cols-2">
        <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs dark:border-slate-800 dark:bg-slate-900">
          <h2 className="text-lg font-semibold">Interactive Controls & Novalidate Form</h2>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            Browser native validation is disabled via novalidate to allow testing server validation.
          </p>

          <AppForm onSubmit={handleSubmit} className="mt-4 space-y-4">
            <div>
              <label
                htmlFor="player-nickname"
                className="block text-sm font-medium text-slate-700 dark:text-slate-300"
              >
                Player Nickname
              </label>
              <input
                id="player-nickname"
                type="text"
                required
                minLength={3}
                value={nickname}
                onChange={(event) => setNickname(event.target.value)}
                placeholder="Enter CS2 nickname"
                className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 focus:border-indigo-500 focus:outline-none dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
              />
            </div>

            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label
                  htmlFor="premier-rank"
                  className="block text-sm font-medium text-slate-700 dark:text-slate-300"
                >
                  Premier Rating Picker
                </label>
                <select
                  id="premier-rank"
                  value={targetRank}
                  onChange={(event) => setTargetRank(event.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 focus:border-indigo-500 focus:outline-none dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
                >
                  <option value="10000">10,000+</option>
                  <option value="15000">15,000+</option>
                  <option value="20000">20,000+</option>
                  <option value="25000">25,000+</option>
                </select>
              </div>

              <div>
                <label
                  htmlFor="match-date"
                  className="block text-sm font-medium text-slate-700 dark:text-slate-300"
                >
                  Target Date Picker
                </label>
                <input
                  id="match-date"
                  type="date"
                  value={matchDate}
                  onChange={(event) => setMatchDate(event.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 focus:border-indigo-500 focus:outline-none dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
                />
              </div>
            </div>

            <div>
              <div className="flex items-center justify-between text-sm">
                <label htmlFor="fuzzifier-slider" className="font-medium text-slate-700 dark:text-slate-300">
                  Fuzzy Parameter m
                </label>
                <span className="font-mono text-xs text-indigo-600 dark:text-indigo-400">
                  {fuzzyWeight.toFixed(2)}
                </span>
              </div>
              <input
                id="fuzzifier-slider"
                type="range"
                min={1.25}
                max={3.0}
                step={0.05}
                value={fuzzyWeight}
                onChange={(event) => setFuzzyWeight(Number(event.target.value))}
                className="mt-2 w-full accent-indigo-600"
              />
            </div>

            <div className="flex items-center justify-between rounded-xl border border-slate-200 px-3 py-2.5 dark:border-slate-800">
              <span className="text-sm font-medium text-slate-700 dark:text-slate-300">
                Verified Steam Link Only
              </span>
              <button
                type="button"
                role="switch"
                aria-checked={onlyVerified}
                onClick={() => setOnlyVerified((prev) => !prev)}
                className={`relative inline-flex h-6 w-11 items-center rounded-full transition-colors ${
                  onlyVerified ? "bg-indigo-600" : "bg-slate-300 dark:bg-slate-700"
                }`}
              >
                <span
                  className={`inline-block h-4 w-4 transform rounded-full bg-white transition-transform ${
                    onlyVerified ? "translate-x-6" : "translate-x-1"
                  }`}
                />
              </button>
            </div>

            <LoadingOverlay visible={asyncDemo.isPending} />

            {formFeedback && (
              <p className="rounded-lg border border-emerald-300 bg-emerald-50 px-3 py-2 text-xs text-emerald-900 dark:border-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-200">
                {formFeedback} (Completed submissions: {submitCount})
              </p>
            )}

            <ActionButton type="submit" isPending={asyncDemo.isPending} pendingLabel="Submitting...">
              Submit with Double-Submit Lock
            </ActionButton>
          </AppForm>
        </section>

        <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs dark:border-slate-800 dark:bg-slate-900">
          <h2 className="text-lg font-semibold">Dedicated HTTP Error Views</h2>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            Trigger any standard API error status to preview the dedicated error boundary view.
          </p>

          <div className="mt-4 grid gap-3 sm:grid-cols-2">
            {DEMO_HTTP_ERRORS.map((item) => (
              <ActionButton
                key={item.status}
                variant="secondary"
                onClick={() =>
                  reportHttpError({
                    status: item.status,
                    title: item.title,
                    detail: item.detail,
                    traceId: `demo-${item.status}-trace`
                  })
                }
              >
                Simulate HTTP {item.status}
              </ActionButton>
            ))}
          </div>
        </section>
      </div>
    </div>
  );
}
