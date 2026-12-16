import { useTranslation } from "react-i18next";
import { api } from "../../api/client";
import { LoyaltyTier, LoyaltyTransactionType, type LoyaltyTransaction } from "../../api/types";
import { ErrorState, ListSkeleton } from "../../components/States";
import { localeFor, useDisplaySettings, useMoney } from "../../i18n/DisplaySettings";
import { useAsync } from "../../lib/useAsync";
import { useStudent } from "./StudentArea";

// Cardul de fidelitate al studentului: sold, nivel + progres, catalog de recompense și istoric.
// Backend-ul e sursa de adevăr (GET /api/v2/me/loyalty); aici doar afișăm, în limba și valuta alese.

const TIER_KEY: Record<number, string> = {
  [LoyaltyTier.Bronze]: "loyalty.tierBronze",
  [LoyaltyTier.Silver]: "loyalty.tierSilver",
  [LoyaltyTier.Gold]: "loyalty.tierGold",
};

// Lower bound of each tier in lifetime points — mirrors Domain/Loyalty/LoyaltyTierPolicy.cs.
const TIER_FLOOR: Record<number, number> = {
  [LoyaltyTier.Bronze]: 0,
  [LoyaltyTier.Silver]: 1000,
  [LoyaltyTier.Gold]: 2500,
};

const TX_KEY: Record<number, string> = {
  [LoyaltyTransactionType.Earned]: "loyalty.txEarned",
  [LoyaltyTransactionType.Redeemed]: "loyalty.txRedeemed",
  [LoyaltyTransactionType.Refunded]: "loyalty.txRefunded",
};

/** Multiplicatorul ca „1,2" / „1.2" după limbă, fără zecimale inutile. */
function formatMultiplier(factor: number, locale: string): string {
  return factor.toLocaleString(locale, { minimumFractionDigits: 1, maximumFractionDigits: 2 });
}

export function LoyaltyPanel() {
  const { t } = useTranslation();
  const { language } = useDisplaySettings();
  const locale = localeFor(language);
  const money = useMoney();
  const student = useStudent();
  const loyalty = useAsync(() => api.student.loyalty(), [student.id], 30_000);

  if (loyalty.state.kind === "loading") {
    return (
      <section className="loyalty" aria-busy="true">
        <h1 className="h1">{t("loyalty.title")}</h1>
        <ListSkeleton rows={4} label={t("loyalty.loading")} />
      </section>
    );
  }

  if (loyalty.state.kind === "error") {
    return (
      <section className="loyalty">
        <h1 className="h1">{t("loyalty.title")}</h1>
        <ErrorState error={loyalty.state.error} onRetry={loyalty.reload} />
      </section>
    );
  }

  const data = loyalty.state.data;
  const tierLabel = t(TIER_KEY[data.tier] ?? "loyalty.tierBronze");

  // Progresul către nivelul următor: cât din intervalul nivelului curent a parcurs studentul.
  // Pragul de jos al nivelului curent oglindește LoyaltyTierPolicy (Bronze 0, Silver 1000, Gold 2500).
  const nextThreshold = data.nextTierThreshold;
  const tierFloor = TIER_FLOOR[data.tier] ?? 0;
  const progressPercent =
    nextThreshold === null
      ? 100
      : Math.min(
        100,
        Math.max(0, Math.round(((data.lifetimeEarnedPoints - tierFloor) / (nextThreshold - tierFloor)) * 100)),
      );
  const pointsToNext = nextThreshold === null ? 0 : Math.max(0, nextThreshold - data.lifetimeEarnedPoints);

  return (
    <section className="loyalty" aria-labelledby="loyalty-title">
      <div className="loyalty__head">
        <h1 id="loyalty-title" className="h1">
          {t("loyalty.title")}
        </h1>
        <p className="hint">{t("loyalty.subtitle")}</p>
      </div>

      <div className="loyalty-card">
        <div className="loyalty-card__balance">
          <span className="loyalty-card__balance-value num">{data.pointsBalance.toLocaleString(locale)}</span>
          <span className="loyalty-card__balance-label">{t("loyalty.balance")}</span>
        </div>
        <dl className="loyalty-card__meta">
          <div>
            <dt>{t("loyalty.tier")}</dt>
            <dd>
              <span className={`badge loyalty-tier loyalty-tier--${data.tier}`}>{tierLabel}</span>
            </dd>
          </div>
          <div>
            <dt>{t("loyalty.lifetime")}</dt>
            <dd className="num">{data.lifetimeEarnedPoints.toLocaleString(locale)}</dd>
          </div>
        </dl>
      </div>

      <p className="loyalty__multiplier">
        {t("loyalty.multiplier", { factor: formatMultiplier(data.effectiveMultiplier, locale) })}
        {data.multiplierResetActive && <span className="loyalty__reset-note"> {t("loyalty.multiplierResetNote")}</span>}
      </p>

      <div className="loyalty-progress">
        <div
          className="loyalty-progress__bar"
          role="progressbar"
          aria-valuemin={0}
          aria-valuemax={nextThreshold ?? data.lifetimeEarnedPoints}
          aria-valuenow={data.lifetimeEarnedPoints}
          aria-label={
            nextThreshold === null
              ? t("loyalty.progressMax")
              : t("loyalty.progressAria", { current: data.lifetimeEarnedPoints, threshold: nextThreshold })
          }
        >
          <span className="loyalty-progress__fill" style={{ width: `${progressPercent}%` }} />
        </div>
        <p className="hint">
          {nextThreshold === null
            ? t("loyalty.progressMax")
            : t("loyalty.progressToNext", {
              points: pointsToNext,
              tier: t(TIER_KEY[data.tier === LoyaltyTier.Bronze ? LoyaltyTier.Silver : LoyaltyTier.Gold]),
            })}
        </p>
      </div>

      <section className="loyalty-rewards" aria-labelledby="loyalty-rewards-title">
        <h2 id="loyalty-rewards-title" className="h2">
          {t("loyalty.rewardsTitle")}
        </h2>
        <ul className="loyalty-rewards__list">
          {data.rewards.map((reward) => {
            const affordable = data.pointsBalance >= reward.costPoints;
            return (
              <li key={reward.code} className={`loyalty-reward ${affordable ? "" : "loyalty-reward--locked"}`}>
                <span className="loyalty-reward__discount">{t("loyalty.rewardDiscount", { amount: money(reward.discountRon, 2) })}</span>
                <span className="loyalty-reward__cost num">{t("loyalty.rewardCost", { points: reward.costPoints.toLocaleString(locale) })}</span>
                <span className={`badge ${affordable ? "badge--done" : "badge--neutral"}`}>
                  {affordable
                    ? t("loyalty.rewardAffordable")
                    : t("loyalty.rewardLocked", { points: (reward.costPoints - data.pointsBalance).toLocaleString(locale) })}
                </span>
              </li>
            );
          })}
        </ul>
      </section>

      <section className="loyalty-ledger" aria-labelledby="loyalty-ledger-title">
        <h2 id="loyalty-ledger-title" className="h2">
          {t("loyalty.ledgerTitle")}
        </h2>
        {data.transactions.length === 0 ? (
          <p className="hint">{t("loyalty.ledgerEmpty")}</p>
        ) : (
          <ul className="loyalty-ledger__list">
            {data.transactions.map((tx) => (
              <LedgerRow key={tx.id} tx={tx} locale={locale} />
            ))}
          </ul>
        )}
      </section>
    </section>
  );
}

function LedgerRow({ tx, locale }: { tx: LoyaltyTransaction; locale: string }) {
  const { t } = useTranslation();
  const positive = tx.pointsDelta >= 0;
  const date = new Date(tx.createdAtUtc).toLocaleDateString(locale, { day: "numeric", month: "short", year: "numeric" });
  return (
    <li className="loyalty-ledger__row">
      <span className="loyalty-ledger__kind">{t(TX_KEY[tx.transactionType] ?? "loyalty.txEarned")}</span>
      <span className="loyalty-ledger__date">{date}</span>
      <span className={`loyalty-ledger__delta num ${positive ? "is-positive" : "is-negative"}`}>
        {positive ? "+" : ""}
        {tx.pointsDelta.toLocaleString(locale)}
      </span>
    </li>
  );
}
