import { useEffect, useMemo, useRef, useState } from "react";
import { Trans, useTranslation } from "react-i18next";
import { Link, useNavigate } from "react-router-dom";
import { api } from "../../api/client";
import {
  errorMessage,
  formatPenaltyDateTime,
  isAllergenConflict,
  isLoyaltyRedeemError,
  isNotFound,
  isPickupWindowCrowdedError,
  isStudentSuspendedError,
} from "../../api/errors";
import { ACTIVE_STATUSES, allergenLabel, statusLabel } from "../../api/labels";
import { DIETARY_FILTER_TAGS, PaymentMethod, type MenuItem, type PickupRecommendation, type PickupWindowCapacity, type PickupWindowLoad } from "../../api/types";
import { localeFor, useDisplaySettings, useMoney } from "../../i18n/DisplaySettings";
import { Empty, ErrorState, Loading, Notice } from "../../components/States";
import {
  friendlyDay,
  formatTime,
  isBeforeCutoff,
  isoDate,
  localDateTime,
  pickupSlots,
  SLOT_LENGTH,
  today,
  tomorrow,
} from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";
import { LastMinuteOffers } from "./LastMinuteOffers";
import { PenaltyStatusBanner } from "./PenaltyStatusBanner";
import { usePenalty, useStudent } from "./StudentArea";

// Opțiunea „fără un ingredient" (removedIngredients) e acceptată de POST /orders, dar
// GET /orders nu o mai întoarce, deci bucătăria n-ar vedea-o. Am scos-o intenționat din interfață.
interface Line {
  quantity: number;
}

interface SlotOption {
  minutes: number;
  label: string;
  start: string;
  end: string;
  capacity: PickupWindowCapacity | null;
}

const MAX_PORTIONS = 10;
const LOW_SPOTS_THRESHOLD = 3;

export function StudentMenu() {
  const { t } = useTranslation();
  const money = useMoney();
  const student = useStudent();
  const navigate = useNavigate();
  const canOrderToday = isBeforeCutoff();
  const [date, setDate] = useState(canOrderToday ? today() : tomorrow());
  const [slot, setSlot] = useState<number | "">("");
  const [lines, setLines] = useState<Record<string, Line>>({});
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [slotNotice, setSlotNotice] = useState<string | null>(null);
  const [selectedTags, setSelectedTags] = useState<string[]>([]);
  // Devine true după ce backend-ul a refuzat comanda din cauza alergenilor; următorul click o trimite
  // cu acknowledgeAllergens = true (backend-ul decide, interfața doar cere confirmarea).
  const [needsAck, setNeedsAck] = useState(false);
  // Metoda de plată aleasă la checkout (implicit numerar, ca până acum).
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>(PaymentMethod.Cash);
  // Recompensa de fidelitate aleasă la checkout (codul ei), sau "" pentru fără reducere.
  const [rewardCode, setRewardCode] = useState("");
  const myAllergies = new Set(student.allergies ?? []);
  const myAllergyNames = new Set((student.allergies ?? []).map((a) => allergenLabel(a, t).toLowerCase()));
  const myCustomAllergies = new Set((student.customAllergies ?? []).map((a) => a.toLowerCase()));

  // Meniul zilei dă doar ID-uri; numele și prețurile vin din catalog.
  const menu = useAsync(async () => {
    const [items, daily] = await Promise.all([
      api.student.menuItems(),
      api.student.dailyMenuByDate(date).catch((e) => {
        if (isNotFound(e)) return null;
        throw e;
      }),
    ]);
    if (!daily) return [] as MenuItem[];
    const byId = new Map(items.map((i) => [i.id, i]));
    return daily.menuItemIds.map((id) => byId.get(id)).filter((i): i is MenuItem => !!i);
  }, [date]);

  const { penalty, refreshPenalty } = usePenalty();
  const restricted = penalty?.isRestricted === true;
  const restrictedUntilLabel = penalty?.restrictedUntil ? formatPenaltyDateTime(penalty.restrictedUntil) : null;

  const active = useAsync(
    async () => (await api.student.orders()).filter((o) => ACTIVE_STATUSES.includes(o.status)),
    [student.id],
  );

  // Soldul și catalogul de recompense pentru selectorul de la checkout. Dacă nu se încarcă,
  // checkout-ul funcționează normal, doar fără opțiunea de puncte.
  const loyalty = useAsync(() => api.student.loyalty().catch(() => null), [student.id], 30_000);
  const loyaltyData = loyalty.state.kind === "ready" ? loyalty.state.data : null;

  // Gradul de ocupare pe ferestre de 15 minute se reîmprospătează automat la 10s.
  const pickupWindows = useAsync(
    () => api.student.pickupWindows(date).catch(() => null),
    [date],
    10_000,
  );

  const slotOptions = useMemo<SlotOption[]>(() => {
    const now = new Date();
    const isToday = date === isoDate(now);
    const nowMinutes = now.getHours() * 60 + now.getMinutes();

    if (pickupWindows.state.kind === "ready" && pickupWindows.state.data !== null) {
      return pickupWindows.state.data
        .map((w) => {
          const d = new Date(w.windowStart);
          const minutes = d.getHours() * 60 + d.getMinutes();
          return {
            minutes,
            label: `${formatTime(w.windowStart)} – ${formatTime(w.windowEnd)}`,
            start: w.windowStart,
            end: w.windowEnd,
            capacity: w,
          };
        })
        .filter((opt) => !isToday || opt.minutes > nowMinutes);
    }

    return pickupSlots(date, now).map((m) => {
      const start = localDateTime(date, m);
      const end = localDateTime(date, m + SLOT_LENGTH);
      return {
        minutes: m,
        label: `${formatTime(start)} – ${formatTime(end)}`,
        start,
        end,
        capacity: null,
      };
    });
  }, [date, pickupWindows.state]);

  useEffect(() => {
    if (slot === "") return;
    const selected = slotOptions.find((s) => s.minutes === slot);
    if (selected?.capacity?.isFull) {
      setSlot("");
      setSlotNotice(t("menu.slotDeselected"));
    }
  }, [slot, slotOptions, t]);

  const items = menu.state.kind === "ready" ? menu.state.data : [];
  const filteredItems = useMemo(() => {
    if (selectedTags.length === 0) return items;
    return items.filter((item) => {
      const tags = new Set((item.dietaryTags ?? []).map((t) => t.toLowerCase()));
      return selectedTags.every((t) => tags.has(t.toLowerCase()));
    });
  }, [items, selectedTags]);

  function toggleDietaryTag(tag: string) {
    setSelectedTags((prev) => (prev.includes(tag) ? prev.filter((t) => t !== tag) : [...prev, tag]));
  }
  const chosen = items.filter((i) => (lines[i.id]?.quantity ?? 0) > 0);
  const total = chosen.reduce((sum, i) => sum + i.price * lines[i.id].quantity, 0);
  const portions = chosen.reduce((sum, i) => sum + lines[i.id].quantity, 0);
  const currency = chosen[0]?.currency ?? items[0]?.currency ?? 0;

  // Previzualizarea reducerii din puncte. Backend-ul rămâne sursa de adevăr; aici oglindim
  // LoyaltyRedeemPolicy: discount din recompensă, FinalTotal = Max(0, subtotal - discount).
  const balance = loyaltyData?.pointsBalance ?? 0;
  // A reward is only usable on a RON cart the student can currently afford; anything else is
  // treated as "no reward" even if a stale code lingers in state (guarded by the effect below).
  const rewardsUsable = currency === 2;
  const selectedReward =
    rewardsUsable
      ? loyaltyData?.rewards.find((r) => r.code === rewardCode && balance >= r.costPoints) ?? null
      : null;
  const discount = selectedReward ? selectedReward.discountRon : 0;
  const finalTotal = Math.max(0, total - discount);
  const pointsAfter = selectedReward ? balance - selectedReward.costPoints : balance;

  // Drop a selected reward that is no longer valid: the cart left RON, or the balance dropped
  // below its cost (e.g. after a background refresh or a concurrent redemption elsewhere).
  useEffect(() => {
    if (rewardCode === "") return;
    const stillValid = currency === 2 && (loyaltyData?.rewards.some((r) => r.code === rewardCode && balance >= r.costPoints) ?? false);
    if (!stillValid) setRewardCode("");
  }, [rewardCode, currency, balance, loyaltyData]);

  // Recomandarea de interval: ține cont de coș (timpul de gătire) și de cât de plin e fiecare interval.
  const cartIds = chosen.flatMap((i) => Array<string>(lines[i.id].quantity).fill(i.id));
  const recommendation = useAsync(
    () => api.student.pickupRecommendation(date, cartIds).catch(() => null),
    [date, cartIds.join(",")],
    10_000,
  );
  const lastRecommendation = useRef<PickupRecommendation | null>(null);
  if (recommendation.state.kind === "ready") lastRecommendation.current = recommendation.state.data;
  const rec = lastRecommendation.current?.date === date ? lastRecommendation.current : null;
  const loads = new Map<number, PickupWindowLoad>();
  rec?.windows.forEach((w) => {
    const d = new Date(w.windowStart);
    loads.set(d.getHours() * 60 + d.getMinutes(), w);
  });

  function changeDay(next: string) {
    setDate(next);
    setSlot("");
    setSlotNotice(null);
    setLines({});
    setError(null);
    setNeedsAck(false);
    setRewardCode("");
  }

  function setQuantity(id: string, quantity: number) {
    setLines((prev) => ({
      ...prev,
      [id]: { quantity: Math.max(0, Math.min(MAX_PORTIONS, quantity)) },
    }));
    setNeedsAck(false);
  }

  async function placeOrder() {
    const selectedSlot = slotOptions.find((s) => s.minutes === slot);
    if (!selectedSlot || selectedSlot.capacity?.isFull) {
      return setError(t("menu.chooseSlot"));
    }
    setBusy(true);
    setError(null);
    setSlotNotice(null);
    try {
      const order = await api.student.placeOrder({
        pickupWindow: { start: selectedSlot.start, end: selectedSlot.end },
        lines: chosen.map((i) => ({ menuItemId: i.id, quantity: lines[i.id].quantity })),
        acknowledgeAllergens: needsAck,
        paymentMethod,
        ...(selectedReward ? { rewardCode: selectedReward.code } : {}),
      });
      // Soldul s-a schimbat dacă s-au folosit puncte; reîmprospătăm cardul de fidelitate.
      if (order.pointsRedeemed > 0) void loyalty.refresh();
      if (paymentMethod === PaymentMethod.Card) {
        // Comanda e în AwaitingPayment: mergem la ecranul de plată, cu rezultatul creării
        // (inclusiv client secret-ul Stripe, care nu se mai întoarce de la GET).
        navigate(`/student/plata/${order.id}`, { state: { created: order } });
      } else {
        navigate(`/student/comanda/${order.id}`, { state: { justPlaced: true, paidCash: true } });
      }
    } catch (err) {
      if (isStudentSuspendedError(err)) {
        void refreshPenalty();
      }
      if (isPickupWindowCrowdedError(err)) {
        setSlot("");
        void pickupWindows.refresh();
      }
      // A loyalty redemption that lost a concurrent race or ran short of points leaves the balance
      // unchanged on the server; refresh the card so the preview reflects the true balance.
      if (isLoyaltyRedeemError(err)) void loyalty.refresh();
      const conflict = isAllergenConflict(err);
      setNeedsAck(conflict);
      setError(errorMessage(err, "placeOrder") + (conflict ? t("menu.confirmAllergens") : ""));
      setBusy(false);
    }
  }

  const titleDay = friendlyDay(date);

  return (
    <section className="student">

      {active.state.kind === "ready" && active.state.data.length > 0 && (
        <Link className="active-order" to={`/student/comanda/${active.state.data[0].id}`}>
          <span>
            <Trans
              i18nKey="menu.activeOrder"
              values={{
                status: statusLabel(t, active.state.data[0].status),
                time: formatTime(active.state.data[0].pickupWindow.start),
              }}
              components={[<strong />]}
            />
          </span>
          <span aria-hidden="true">→</span>
        </Link>
      )}

      <PenaltyStatusBanner />

      <h1 className="h1">{t("menu.title", { day: titleDay })}</h1>

      <fieldset className="segmented" aria-describedby="cutoff-hint">
        <legend className="visually-hidden">{t("menu.dayLegend")}</legend>
        <label className={`segmented__item ${!canOrderToday ? "is-disabled" : ""}`}>
          <input type="radio" name="day" checked={date === today()} disabled={!canOrderToday} onChange={() => changeDay(today())} />
          {t("menu.today")}
        </label>
        <label className="segmented__item">
          <input type="radio" name="day" checked={date === tomorrow()} onChange={() => changeDay(tomorrow())} />
          {t("menu.tomorrow")}
        </label>
      </fieldset>
      <p id="cutoff-hint" className="hint">
        {canOrderToday ? t("menu.cutoffOpen") : t("menu.cutoffClosed")}
      </p>

      <LastMinuteOffers />

      {menu.state.kind === "loading" && <Loading label={t("menu.menuLoading")} />}
      {menu.state.kind === "error" && <ErrorState error={menu.state.error} onRetry={menu.reload} />}
      {menu.state.kind === "ready" && items.length === 0 && (
        <Empty title={t("menu.notPublished", { day: titleDay })}>
          {t("menu.notPublishedHint")}{" "}
          {date === today() && (
            <button type="button" className="link" onClick={() => changeDay(tomorrow())}>
              {t("menu.seeTomorrow")}
            </button>
          )}
        </Empty>
      )}

      {items.length > 0 && (
        <>
          <div className="dietary-filter" role="group" aria-label={t("menu.dietaryFilterLabel")}>
            <button
              type="button"
              className={`filter-pill ${selectedTags.length === 0 ? "is-active" : ""}`}
              onClick={() => setSelectedTags([])}
              aria-pressed={selectedTags.length === 0}
            >
              {t("menu.filterAll")}
            </button>
            {DIETARY_FILTER_TAGS.map((tag) => {
              const activeTag = selectedTags.includes(tag);
              return (
                <button
                  key={tag}
                  type="button"
                  className={`filter-pill ${activeTag ? "is-active" : ""}`}
                  onClick={() => toggleDietaryTag(tag)}
                  aria-pressed={activeTag}
                >
                  {tag}
                </button>
              );
            })}
          </div>

          {filteredItems.length === 0 ? (
            <Empty title={t("menu.noMatch")}>
              <button type="button" className="link" onClick={() => setSelectedTags([])}>
                {t("menu.resetFilters")}
              </button>
            </Empty>
          ) : (
            <ul className="dish-list">
              {filteredItems.map((item) => {
                const qty = lines[item.id]?.quantity ?? 0;
                const standardAllergens = item.allergens ?? [];
                const customAllergens = item.customAllergens ?? [];
                const hasAllergens = standardAllergens.length > 0 || customAllergens.length > 0;
                return (
                  <li key={item.id} className={`dish ${qty > 0 ? "dish--chosen" : ""}`}>
                    <div className="dish__main">
                      <div className="dish__title-row">
                        <h2 className="dish__name">{item.name}</h2>
                        <DishRating item={item} />
                      </div>
                      {item.description && <p className="dish__desc">{item.description}</p>}
                      {item.dietaryTags && item.dietaryTags.length > 0 && (
                        <div className="dish__tags" aria-label={t("menu.dietaryTagsLabel")}>
                          {item.dietaryTags.map((tag) => (
                            <span key={tag} className="badge badge--done">
                              {tag}
                            </span>
                          ))}
                        </div>
                      )}
                      {hasAllergens && (
                        <p className="dish__allergens">
                          {t("menu.contains")}
                          {standardAllergens.map((a, idx) => {
                            const label = allergenLabel(a, t).toLowerCase();
                            const isMine = myAllergies.has(a) || myCustomAllergies.has(label);
                            return (
                              <span key={`std-${a}`}>
                                {idx > 0 && ", "}
                                {isMine ? (
                                  <strong className="dish__allergen--mine">{t("menu.yourAllergen", { allergen: label })}</strong>
                                ) : (
                                  label
                                )}
                              </span>
                            );
                          })}
                          {customAllergens.map((custom, idx) => {
                            const lower = custom.toLowerCase();
                            const isMine = myCustomAllergies.has(lower) || myAllergyNames.has(lower);
                            const needsComma = standardAllergens.length > 0 || idx > 0;
                            return (
                              <span key={`cst-${lower}`}>
                                {needsComma && ", "}
                                {isMine ? (
                                  <strong className="dish__allergen--mine">{t("menu.yourAllergen", { allergen: custom })}</strong>
                                ) : (
                                  custom
                                )}
                              </span>
                            );
                          })}
                        </p>
                      )}
                    </div>
                    <div className="dish__side">
                      <span className="price">{money(item.price, item.currency)}</span>
                      <div className="stepper" role="group" aria-label={t("menu.portionsLabel", { name: item.name })}>
                        <button type="button" onClick={() => setQuantity(item.id, qty - 1)} disabled={qty === 0} aria-label={t("menu.decreasePortion", { name: item.name })}>
                          −
                        </button>
                        <output aria-live="polite">{qty}</output>
                        <button type="button" onClick={() => setQuantity(item.id, qty + 1)} disabled={qty >= MAX_PORTIONS} aria-label={t("menu.increasePortion", { name: item.name })}>
                          +
                        </button>
                      </div>
                    </div>
                  </li>
                );
              })}
            </ul>
          )}

          <fieldset className="slot-picker" aria-describedby="slot-picker-hint">
            <legend className="label">{t("menu.whenPickup")}</legend>
            <p id="slot-picker-hint" className="hint">
              {t("menu.slotHint")}
            </p>
            {rec && (
              <p className={`slot-reco ${rec.recommended ? "" : "slot-reco--none"}`} role="status">
                <strong>
                  {rec.recommended && <span aria-hidden="true">★ </span>}
                  {rec.reason}
                </strong>
                <span className="slot-reco__how">{t("menu.recoHow")}</span>
              </p>
            )}
            {slotNotice && (
              <Notice tone="warning" onClose={() => setSlotNotice(null)}>
                {slotNotice}
              </Notice>
            )}
            {slotOptions.length === 0 ? (
              <p className="hint">{t("menu.noSlots", { day: titleDay })}</p>
            ) : (
              <div className="slot-grid">
                {slotOptions.map((opt) => {
                  const cap = opt.capacity;
                  const isFull = cap?.isFull === true;
                  const isLow = cap !== null && !isFull && cap.remainingSpots <= LOW_SPOTS_THRESHOLD;
                  const isChosen = slot === opt.minutes && !isFull;
                  const load = loads.get(opt.minutes);

                  return (
                    <label
                      key={opt.minutes}
                      className={`slot-card ${isChosen ? "slot-card--chosen" : ""} ${isFull ? "slot-card--full" : ""} ${load?.isRecommended && !isFull ? "slot-card--recommended" : ""}`}
                    >
                      <input
                        type="radio"
                        name="pickup-slot"
                        value={opt.minutes}
                        checked={isChosen}
                        disabled={isFull}
                        onChange={() => {
                          setSlot(opt.minutes);
                          setSlotNotice(null);
                          setError(null);
                        }}
                      />
                      <span className="slot-card__top">
                        <span className="slot-card__time num">{opt.label}</span>
                        {cap &&
                          (isFull ? (
                            <span className="badge badge--problem">
                              {t("menu.slotFull", { booked: cap.bookedCount, max: cap.maxCapacity })}
                            </span>
                          ) : isLow ? (
                            <span className="badge badge--soon">
                              {cap.remainingSpots === 1 ? t("menu.lastSpot") : t("menu.lastSpots", { count: cap.remainingSpots })}
                            </span>
                          ) : (
                            <span className="badge badge--neutral">{t("menu.freeSpots", { count: cap.remainingSpots })}</span>
                          ))}
                      </span>
                      {cap && !isFull && (
                        <span className="slot-card__meta num">
                          {t("menu.spotsBooked", { booked: cap.bookedCount, max: cap.maxCapacity })}
                        </span>
                      )}
                      {load && (
                        <span className="slot-load" aria-hidden="true">
                          <span className="slot-load__fill" style={{ width: `${load.loadPercent}%` }} />
                        </span>
                      )}
                      {load?.isRecommended && !isFull && <span className="badge badge--done slot-card__reco">{t("menu.recommended")}</span>}
                      {load?.unavailableReason === "NotReadyInTime" && (
                        <span className="slot-card__meta">{t("menu.notReadyInTime")}</span>
                      )}
                    </label>
                  );
                })}
              </div>
            )}
          </fieldset>

          <div className="checkout" aria-live="polite">
            {error && <Notice tone="error">{error}</Notice>}
            <fieldset className="pay-method">
              <legend className="label">{t("checkout.payWith")}</legend>
              <div className="pay-method__options">
                <label className={`pay-method__option ${paymentMethod === PaymentMethod.Cash ? "is-active" : ""}`}>
                  <input
                    type="radio"
                    name="payment-method"
                    checked={paymentMethod === PaymentMethod.Cash}
                    onChange={() => setPaymentMethod(PaymentMethod.Cash)}
                  />
                  <span className="pay-method__name">{t("checkout.cash")}</span>
                  <span className="pay-method__hint">{t("checkout.cashHint")}</span>
                </label>
                <label className={`pay-method__option ${paymentMethod === PaymentMethod.Card ? "is-active" : ""}`}>
                  <input
                    type="radio"
                    name="payment-method"
                    checked={paymentMethod === PaymentMethod.Card}
                    onChange={() => setPaymentMethod(PaymentMethod.Card)}
                  />
                  <span className="pay-method__name">{t("checkout.card")}</span>
                  <span className="pay-method__hint">{t("checkout.cardHint")}</span>
                </label>
              </div>
            </fieldset>

            {loyaltyData && loyaltyData.rewards.length > 0 && currency === 2 && portions > 0 && (
              <fieldset className="reward-picker">
                <legend className="label">{t("checkout.usePoints")}</legend>
                <p className="hint">{t("checkout.rewardBalance", { points: balance })}</p>
                <label className="visually-hidden" htmlFor="reward-select">
                  {t("checkout.usePoints")}
                </label>
                <select
                  id="reward-select"
                  className="reward-picker__select"
                  value={rewardCode}
                  onChange={(e) => {
                    setRewardCode(e.target.value);
                    setError(null);
                  }}
                >
                  <option value="">{t("checkout.usePointsNone")}</option>
                  {loyaltyData.rewards.map((reward) => {
                    const affordable = balance >= reward.costPoints;
                    return (
                      <option key={reward.code} value={reward.code} disabled={!affordable}>
                        {t("checkout.rewardOption", { discount: money(reward.discountRon, 2), points: reward.costPoints })}
                        {affordable ? "" : ` — ${t("loyalty.rewardLocked", { points: reward.costPoints - balance })}`}
                      </option>
                    );
                  })}
                </select>

                {selectedReward && (
                  <dl className="reward-preview" aria-live="polite">
                    <div>
                      <dt>{t("checkout.subtotal")}</dt>
                      <dd className="num">{money(total, currency)}</dd>
                    </div>
                    <div className="reward-preview__discount">
                      <dt>{t("checkout.discount")}</dt>
                      <dd className="num">−{money(discount, 2)}</dd>
                    </div>
                    <div className="reward-preview__final">
                      <dt>{t("checkout.finalTotal")}</dt>
                      <dd className="num">{money(finalTotal, currency)}</dd>
                    </div>
                    <p className="hint reward-preview__after">{t("checkout.pointsAfter", { points: Math.max(0, pointsAfter) })}</p>
                  </dl>
                )}
              </fieldset>
            )}

            <div className="checkout__row">
              <div>
                <span className="checkout__total">{money(selectedReward ? finalTotal : total, currency)}</span>
                <span className="checkout__count">
                  {portions === 0
                    ? t("menu.nothingChosen")
                    : t(portions === 1 ? "common.portionsOne" : "common.portionsOther", { count: portions })}
                </span>
              </div>
              <button type="button" className="btn btn--primary" onClick={placeOrder} disabled={busy || portions === 0 || restricted}>
                {busy
                  ? t("common.sending")
                  : needsAck
                    ? t("menu.confirmAndPlace")
                    : paymentMethod === PaymentMethod.Card
                      ? t("checkout.continueToPayment")
                      : t("menu.placeOrder")}
              </button>
            </div>
            {restricted && (
              <p className="checkout__blocked" role="status">
                {t("menu.blockedPrefix")}
                {restrictedUntilLabel ? t("menu.blockedUntil", { date: restrictedUntilLabel }) : ""}
                {t("menu.blockedSuffix", { count: penalty?.noShowCountLast30Days ?? 3 })}
              </p>
            )}
          </div>
        </>
      )}
    </section>
  );
}

/**
 * Nota felului. Cu câmpurile noi (enoughRatings, smoothedRating): nota netezită și „(n evaluări)", sau
 * „prea puține evaluări" sub prag. Fără ele (API mai vechi), afișarea de dinainte.
 */
function DishRating({ item }: { item: MenuItem }) {
  const { t } = useTranslation();
  const { language } = useDisplaySettings();
  const locale = localeFor(language);
  const count = item.ratingCount ?? 0;
  if (count === 0) return null;
  const evaluari = count === 1 ? t("menu.ratingCountOne") : t("menu.ratingCountOther", { count });
  if (item.enoughRatings === true && item.smoothedRating != null)
    return (
      <span className="badge badge--soon num" title={t("menu.ratingTitleSmoothed")}>
        ★ {item.smoothedRating.toLocaleString(locale, { minimumFractionDigits: 1, maximumFractionDigits: 1 })}{" "}
        <span className="visually-hidden">{t("menu.ratingOutOf")}</span>({evaluari})
      </span>
    );
  if (item.enoughRatings === false) return <span className="rating-note">{t("menu.ratingTooFew", { label: evaluari })}</span>;
  if (item.averageRating == null) return null;
  return (
    <span className="badge badge--soon num" title={t("menu.ratingTitleAverage")}>
      ★ {item.averageRating.toLocaleString(locale, { minimumFractionDigits: 1, maximumFractionDigits: 1 })} ({item.ratingCount})
    </span>
  );
}
