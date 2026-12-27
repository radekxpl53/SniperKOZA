import { Clock, FileDown, Gift, PlusCircle, ShoppingBag, Tag, Wallet as WalletIcon } from "lucide-react";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import { ActionButton } from "../components/ui/ActionButton";
import { AppForm } from "../components/ui/AppForm";
import { LoadingOverlay } from "../components/ui/LoadingOverlay";
import { useAuth } from "../context/AuthContext";
import { useAsyncAction } from "../hooks/useAsyncAction";
import {
  claimSignupBonus,
  fetchAddonCatalog,
  fetchLfgPosts,
  fetchUserAddons,
  fetchWallet,
  fetchWalletTransactions,
  getWalletPdfReportUrl,
  purchaseAddon,
  runUtcExpirationWorker,
  seedBillingData,
  topUpWallet
} from "../services/billingLfgApi";
import type {
  ActiveAddon,
  AddonCatalogItem,
  LfgPost,
  PagedResult,
  Wallet,
  WalletTransaction
} from "../types/billingLfg";

const DEMO_SEEDED_USER_ID = "11111111-1111-1111-1111-111111111101";

export function WalletPage() {
  const { user } = useAuth();
  const [targetUserId, setTargetUserId] = useState(user?.id ?? DEMO_SEEDED_USER_ID);
  const [wallet, setWallet] = useState<Wallet | null>(null);
  const [catalog, setCatalog] = useState<AddonCatalogItem[]>([]);
  const [addons, setAddons] = useState<ActiveAddon[]>([]);
  const [lfgPosts, setLfgPosts] = useState<LfgPost[]>([]);
  const [txPage, setTxPage] = useState<PagedResult<WalletTransaction>>({
    items: [],
    page: 1,
    pageSize: 10,
    totalCount: 0,
    totalPages: 0
  });

  const [topUpAmount, setTopUpAmount] = useState("50");
  const [topUpDescription, setTopUpDescription] = useState("Simulated PLN top-up");
  const [discountCode, setDiscountCode] = useState("WINTER20");
  const [selectedLfgPostId, setSelectedLfgPostId] = useState("");
  const [txSearch, setTxSearch] = useState("");
  const [txTypeFilter, setTxTypeFilter] = useState("");
  const [txSortBy, setTxSortBy] = useState("createdAtUtc");
  const [txSortDir, setTxSortDir] = useState<"asc" | "desc">("desc");
  const [page, setPage] = useState(1);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);

  useEffect(() => {
    if (user?.id) {
      setTargetUserId(user.id);
    }
  }, [user?.id]);

  const loadBillingState = useCallback(async () => {
    const [catalogData, addonsData, txData, lfgData] = await Promise.all([
      fetchAddonCatalog(),
      fetchUserAddons(targetUserId),
      fetchWalletTransactions(targetUserId, {
        page,
        pageSize: 10,
        sortBy: txSortBy,
        sortDirection: txSortDir,
        transactionType: txTypeFilter || undefined,
        search: txSearch || undefined
      }),
      fetchLfgPosts({ page: 1, pageSize: 20 })
    ]);

    setCatalog(catalogData);
    setAddons(addonsData);
    setTxPage(txData);
    setLfgPosts(lfgData.items);
    if (lfgData.items.length > 0 && !selectedLfgPostId) {
      setSelectedLfgPostId(lfgData.items[0].id);
    }

    try {
      const walletData = await fetchWallet(targetUserId);
      setWallet(walletData);
    } catch {
      setWallet(null);
    }
  }, [targetUserId, page, txSortBy, txSortDir, txTypeFilter, txSearch, selectedLfgPostId]);

  const loadAction = useAsyncAction(loadBillingState);

  const bonusAction = useAsyncAction(async () => {
    const tx = await claimSignupBonus(targetUserId, `bonus-${targetUserId}`);
    setStatusMessage(`Claimed signup bonus: +${tx.amountPln.toFixed(2)} PLN.`);
    await loadBillingState();
  });

  const topUpAction = useAsyncAction(async () => {
    const tx = await topUpWallet(
      targetUserId,
      Number(topUpAmount),
      `topup-${targetUserId}-${Date.now()}`,
      topUpDescription
    );
    setStatusMessage(`Added +${tx.amountPln.toFixed(2)} PLN. New balance: ${tx.balanceAfterPln.toFixed(2)} PLN.`);
    await loadBillingState();
  });

  const purchaseAction = useAsyncAction(async (item: AddonCatalogItem) => {
    const isBoost = item.addonType.startsWith("LfgPromotion");
    const res = await purchaseAddon(targetUserId, {
      addonType: item.addonType,
      lfgPostId: isBoost ? selectedLfgPostId || null : null,
      discountCode: discountCode.trim() || null,
      idempotencyKey: `buy-${item.addonType}-${Date.now()}`
    });
    setStatusMessage(
      `Purchased ${item.name} for ${res.finalPricePln.toFixed(2)} PLN` +
        (res.discountCode ? ` (applied ${res.discountCode} -${res.discountAppliedPercent}%)` : ".")
    );
    await loadBillingState();
  });

  const seedAction = useAsyncAction(async () => {
    const res = await seedBillingData(120);
    setStatusMessage(`Seeded ${res.walletsCreated} wallets and ${res.transactionsCreated} transactions.`);
    await loadBillingState();
  });

  const expireAction = useAsyncAction(async () => {
    const res = await runUtcExpirationWorker();
    setStatusMessage(
      `UTC Expiration executed: ${res.expiredAddonsCount} addons, ${res.expiredPromotionsCount} LFG boosts, ${res.expiredDiscountsCount} discounts expired.`
    );
    await loadBillingState();
  });

  useEffect(() => {
    void loadAction.execute();
  }, [loadAction.execute]);

  const handleTopUpSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void topUpAction.execute();
  };

  const activeError =
    loadAction.errorMessage ||
    bonusAction.errorMessage ||
    topUpAction.errorMessage ||
    purchaseAction.errorMessage ||
    seedAction.errorMessage ||
    expireAction.errorMessage;

  const isBusy =
    loadAction.isPending ||
    bonusAction.isPending ||
    topUpAction.isPending ||
    purchaseAction.isPending ||
    seedAction.isPending ||
    expireAction.isPending;

  return (
    <div className="space-y-6">
      <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div>
            <div className="flex items-center gap-2">
              <WalletIcon className="h-5 w-5 text-indigo-600 dark:text-indigo-400" />
              <h1 className="text-2xl font-bold tracking-tight">Prepaid PLN Wallet & Addons</h1>
            </div>
            <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">
              Manage your prepaid PLN balance, timed LFG promotions, UTC expiration worker, and QuestPDF financial exports.
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <ActionButton
              variant="secondary"
              isPending={seedAction.isPending}
              onClick={() => void seedAction.execute()}
            >
              Seed 120 Transactions
            </ActionButton>
            <ActionButton
              variant="secondary"
              isPending={expireAction.isPending}
              onClick={() => void expireAction.execute()}
            >
              <Clock className="h-4 w-4" />
              Run UTC Expire
            </ActionButton>
            <a
              href={getWalletPdfReportUrl(targetUserId)}
              target="_blank"
              rel="noreferrer"
              className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-500"
            >
              <FileDown className="h-4 w-4" />
              Download PDF Report
            </a>
          </div>
        </div>

        <div className="mt-4 flex flex-wrap items-center gap-3 border-t border-slate-200 pt-4 dark:border-slate-800">
          <label htmlFor="wallet-user-id" className="text-xs font-medium text-slate-500">
            Active Wallet User ID:
          </label>
          <input
            id="wallet-user-id"
            type="text"
            value={targetUserId}
            onChange={(event) => {
              setTargetUserId(event.target.value);
              setPage(1);
            }}
            className="w-80 rounded-lg border border-slate-300 bg-white px-3 py-1.5 font-mono text-xs dark:border-slate-700 dark:bg-slate-950"
          />
          <ActionButton
            variant="secondary"
            onClick={() => setTargetUserId(DEMO_SEEDED_USER_ID)}
          >
            Use Seeded Demo User
          </ActionButton>
        </div>
      </section>

      <LoadingOverlay visible={isBusy} />

      {statusMessage && (
        <div className="rounded-xl border border-emerald-300 bg-emerald-50 px-4 py-3 text-sm text-emerald-900 dark:border-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-200">
          {statusMessage}
        </div>
      )}

      {activeError && (
        <div className="rounded-xl border border-rose-300 bg-rose-50 px-4 py-3 text-sm text-rose-900 dark:border-rose-800 dark:bg-rose-950/60 dark:text-rose-200">
          {activeError}
        </div>
      )}

      <div className="grid gap-6 lg:grid-cols-3">
        <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs dark:border-slate-800 dark:bg-slate-900">
          <h2 className="text-lg font-semibold">Balance & Top-Up</h2>
          <div className="mt-4 rounded-xl bg-slate-100 p-4 dark:bg-slate-950">
            <span className="text-xs uppercase tracking-wider text-slate-500">Available PLN</span>
            <p className="mt-1 text-3xl font-bold text-indigo-600 dark:text-indigo-400">
              {wallet ? `${wallet.balancePln.toFixed(2)} PLN` : "0.00 PLN"}
            </p>
            <p className="mt-1 text-xs text-slate-500">
              Signup bonus claimed: {wallet?.signupBonusClaimed ? "Yes" : "No"}
            </p>
          </div>

          <div className="mt-4">
            <ActionButton
              variant="secondary"
              className="w-full"
              disabled={Boolean(wallet?.signupBonusClaimed)}
              isPending={bonusAction.isPending}
              onClick={() => void bonusAction.execute()}
            >
              <Gift className="h-4 w-4" />
              Claim 50.00 PLN Welcome Bonus
            </ActionButton>
          </div>

          <AppForm onSubmit={handleTopUpSubmit} className="mt-5 space-y-3 border-t border-slate-200 pt-4 dark:border-slate-800">
            <div>
              <label htmlFor="topup-amount" className="block text-xs font-medium">
                Top-Up Amount (PLN)
              </label>
              <input
                id="topup-amount"
                type="number"
                step="0.01"
                required
                value={topUpAmount}
                onChange={(event) => setTopUpAmount(event.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
            </div>
            <div>
              <label htmlFor="topup-desc" className="block text-xs font-medium">
                Description
              </label>
              <input
                id="topup-desc"
                type="text"
                required
                value={topUpDescription}
                onChange={(event) => setTopUpDescription(event.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
            </div>
            <ActionButton type="submit" isPending={topUpAction.isPending} className="w-full">
              <PlusCircle className="h-4 w-4" />
              Execute Atomic Top-Up
            </ActionButton>
          </AppForm>
        </section>

        <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs lg:col-span-2 dark:border-slate-800 dark:bg-slate-900">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <h2 className="flex items-center gap-2 text-lg font-semibold">
              <ShoppingBag className="h-5 w-5 text-indigo-600 dark:text-indigo-400" />
              Promotions & Timed Addons Store
            </h2>
            <div className="flex flex-wrap items-center gap-2">
              <div className="flex items-center gap-1.5">
                <Tag className="h-4 w-4 text-slate-400" />
                <input
                  type="text"
                  value={discountCode}
                  onChange={(event) => setDiscountCode(event.target.value)}
                  placeholder="Promo code"
                  className="w-28 rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs uppercase dark:border-slate-700 dark:bg-slate-950"
                />
              </div>
              <select
                value={selectedLfgPostId}
                onChange={(event) => setSelectedLfgPostId(event.target.value)}
                aria-label="Target LFG post for boost"
                className="max-w-xs rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs dark:border-slate-700 dark:bg-slate-950"
              >
                <option value="">Select LFG Post for Boost</option>
                {lfgPosts.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.title}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="mt-4 grid gap-3 sm:grid-cols-2">
            {catalog.map((item) => (
              <div
                key={item.addonType}
                className="flex flex-col justify-between rounded-xl border border-slate-200 p-4 dark:border-slate-800"
              >
                <div>
                  <div className="flex items-center justify-between gap-2">
                    <h3 className="font-semibold">{item.name}</h3>
                    {item.activeDiscountCode && (
                      <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-[11px] font-semibold text-emerald-800 dark:bg-emerald-950 dark:text-emerald-300">
                        {item.activeDiscountCode} -{item.discountPercent}%
                      </span>
                    )}
                  </div>
                  <p className="mt-1 text-xs text-slate-600 dark:text-slate-400">{item.description}</p>
                </div>
                <div className="mt-4 flex items-center justify-between">
                  <div>
                    {item.effectivePricePln < item.basePricePln && (
                      <span className="mr-2 text-xs text-slate-400 line-through">
                        {item.basePricePln.toFixed(2)} PLN
                      </span>
                    )}
                    <span className="font-bold text-indigo-600 dark:text-indigo-400">
                      {item.effectivePricePln.toFixed(2)} PLN
                    </span>
                  </div>
                  <ActionButton
                    variant="primary"
                    isPending={purchaseAction.isPending}
                    onClick={() => void purchaseAction.execute(item)}
                  >
                    Buy
                  </ActionButton>
                </div>
              </div>
            ))}
          </div>

          {addons.length > 0 && (
            <div className="mt-6 border-t border-slate-200 pt-4 dark:border-slate-800">
              <h3 className="text-sm font-semibold">User Addons ({addons.length})</h3>
              <div className="mt-2 grid gap-2 sm:grid-cols-2">
                {addons.slice(0, 6).map((addon) => (
                  <div
                    key={addon.id}
                    className="flex items-center justify-between rounded-lg border border-slate-200 px-3 py-2 text-xs dark:border-slate-800"
                  >
                    <span className="font-medium">{addon.addonType}</span>
                    <span
                      className={
                        addon.isActive
                          ? "text-emerald-600 dark:text-emerald-400"
                          : "text-slate-400"
                      }
                    >
                      {addon.isActive
                        ? `Active until ${new Date(addon.expiresAtUtc).toLocaleDateString()}`
                        : "Expired"}
                    </span>
                  </div>
                ))}
              </div>
            </div>
          )}
        </section>
      </div>

      <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 className="text-lg font-semibold">Wallet Transaction History (Backend SFWP)</h2>
          <div className="flex flex-wrap gap-2">
            <input
              type="text"
              value={txSearch}
              onChange={(event) => {
                setTxSearch(event.target.value);
                setPage(1);
              }}
              placeholder="Search description or key..."
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs dark:border-slate-700 dark:bg-slate-950"
            />
            <select
              value={txTypeFilter}
              onChange={(event) => {
                setTxTypeFilter(event.target.value);
                setPage(1);
              }}
              aria-label="Filter transaction type"
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs dark:border-slate-700 dark:bg-slate-950"
            >
              <option value="">All Types</option>
              <option value="SignupBonus">SignupBonus</option>
              <option value="TestTopUp">TestTopUp</option>
              <option value="AddonPurchase">AddonPurchase</option>
              <option value="AdminAdjustment">AdminAdjustment</option>
            </select>
            <select
              value={`${txSortBy}:${txSortDir}`}
              onChange={(event) => {
                const [field, dir] = event.target.value.split(":");
                setTxSortBy(field);
                setTxSortDir(dir as "asc" | "desc");
                setPage(1);
              }}
              aria-label="Sort transactions"
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs dark:border-slate-700 dark:bg-slate-950"
            >
              <option value="createdAtUtc:desc">Newest First</option>
              <option value="createdAtUtc:asc">Oldest First</option>
              <option value="amountPln:desc">Highest Amount</option>
              <option value="amountPln:asc">Lowest Amount</option>
            </select>
          </div>
        </div>

        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="border-b border-slate-200 text-slate-500 dark:border-slate-800">
              <tr>
                <th className="py-2 pr-4">Date UTC</th>
                <th className="py-2 pr-4">Type</th>
                <th className="py-2 pr-4">Amount</th>
                <th className="py-2 pr-4">Balance After</th>
                <th className="py-2 pr-4">Description</th>
                <th className="py-2">Idempotency Key</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-200 dark:divide-slate-800">
              {txPage.items.length === 0 ? (
                <tr>
                  <td colSpan={6} className="py-6 text-center text-slate-500">
                    No transactions found for this wallet.
                  </td>
                </tr>
              ) : (
                txPage.items.map((tx) => (
                  <tr key={tx.id}>
                    <td className="py-2.5 pr-4 whitespace-nowrap">
                      {new Date(tx.createdAtUtc).toLocaleString()}
                    </td>
                    <td className="py-2.5 pr-4">{tx.transactionType}</td>
                    <td
                      className={`py-2.5 pr-4 font-semibold ${
                        tx.amountPln >= 0
                          ? "text-emerald-600 dark:text-emerald-400"
                          : "text-rose-600 dark:text-rose-400"
                      }`}
                    >
                      {tx.amountPln >= 0 ? `+${tx.amountPln.toFixed(2)}` : tx.amountPln.toFixed(2)} PLN
                    </td>
                    <td className="py-2.5 pr-4 font-mono">{tx.balanceAfterPln.toFixed(2)} PLN</td>
                    <td className="py-2.5 pr-4">{tx.description}</td>
                    <td className="py-2.5 font-mono text-[11px] text-slate-500">{tx.idempotencyKey}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>

        <div className="mt-4 flex items-center justify-between text-xs">
          <span>
            Page {txPage.page} of {Math.max(1, txPage.totalPages)} ({txPage.totalCount} total)
          </span>
          <div className="flex gap-2">
            <ActionButton
              variant="secondary"
              disabled={page <= 1}
              onClick={() => setPage((p) => Math.max(1, p - 1))}
            >
              Previous
            </ActionButton>
            <ActionButton
              variant="secondary"
              disabled={page >= txPage.totalPages}
              onClick={() => setPage((p) => p + 1)}
            >
              Next
            </ActionButton>
          </div>
        </div>
      </section>
    </div>
  );
}
