import { useEffect, useMemo, useRef, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { api } from "../../api/client";
import {
  errorMessage,
  formatPenaltyDateTime,
  isAllergenConflict,
  isNotFound,
  isPickupWindowCrowdedError,
  isStudentSuspendedError,
} from "../../api/errors";
import { ACTIVE_STATUSES, STATUS, allergenLabel, money } from "../../api/labels";
import { DIETARY_FILTER_TAGS, type MenuItem, type PickupRecommendation, type PickupWindowCapacity, type PickupWindowLoad } from "../../api/types";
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
  const myAllergies = new Set(student.allergies ?? []);
  const myAllergyNames = new Set((student.allergies ?? []).map((a) => allergenLabel(a).toLowerCase()));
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
      setSlotNotice("Intervalul selectat anterior tocmai s-a completat și a fost deselectat. Te rugăm să alegi alt interval.");
    }
  }, [slot, slotOptions]);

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
      return setError("Alege un interval disponibil în care vii să ridici comanda.");
    }
    setBusy(true);
    setError(null);
    setSlotNotice(null);
    try {
      const order = await api.student.placeOrder({
        pickupWindow: { start: selectedSlot.start, end: selectedSlot.end },
        lines: chosen.map((i) => ({ menuItemId: i.id, quantity: lines[i.id].quantity })),
        acknowledgeAllergens: needsAck,
      });
      navigate(`/student/comanda/${order.id}`, { state: { justPlaced: true } });
    } catch (err) {
      if (isStudentSuspendedError(err)) {
        void refreshPenalty();
      }
      if (isPickupWindowCrowdedError(err)) {
        setSlot("");
        void pickupWindows.refresh();
      }
      const conflict = isAllergenConflict(err);
      setNeedsAck(conflict);
      setError(
        errorMessage(err, "placeOrder") +
          (conflict ? " Dacă știi ce comanzi, apasă din nou pentru a confirma." : ""),
      );
      setBusy(false);
    }
  }

  const titleDay = friendlyDay(date);

  return (
    <section className="student">

      {active.state.kind === "ready" && active.state.data.length > 0 && (
        <Link className="active-order" to={`/student/comanda/${active.state.data[0].id}`}>
          <span>
            Ai o comandă în lucru: <strong>{STATUS[active.state.data[0].status].label}</strong>, ridicare la{" "}
            {formatTime(active.state.data[0].pickupWindow.start)}
          </span>
          <span aria-hidden="true">→</span>
        </Link>
      )}

      <PenaltyStatusBanner />

      <h1 className="h1">Meniul de {titleDay}</h1>

      <fieldset className="segmented" aria-describedby="cutoff-hint">
        <legend className="visually-hidden">Ziua ridicării</legend>
        <label className={`segmented__item ${!canOrderToday ? "is-disabled" : ""}`}>
          <input type="radio" name="day" checked={date === today()} disabled={!canOrderToday} onChange={() => changeDay(today())} />
          Azi
        </label>
        <label className="segmented__item">
          <input type="radio" name="day" checked={date === tomorrow()} onChange={() => changeDay(tomorrow())} />
          Mâine
        </label>
      </fieldset>
      <p id="cutoff-hint" className="hint">
        {canOrderToday
          ? "Pentru azi poți comanda și anula până la 10:00."
          : "Comenzile pentru azi s-au închis la 10:00. Poți comanda pentru mâine."}
      </p>

      <LastMinuteOffers />

      {menu.state.kind === "loading" && <Loading label="Se încarcă meniul…" />}
      {menu.state.kind === "error" && <ErrorState error={menu.state.error} onRetry={menu.reload} />}
      {menu.state.kind === "ready" && items.length === 0 && (
        <Empty title={`Meniul de ${titleDay} nu a fost publicat încă.`}>
          Bucătăria îl publică de obicei cu o zi înainte.{" "}
          {date === today() && (
            <button type="button" className="link" onClick={() => changeDay(tomorrow())}>
              Vezi meniul de mâine
            </button>
          )}
        </Empty>
      )}

      {items.length > 0 && (
        <>
          <div className="dietary-filter" role="group" aria-label="Filtrare după etichete dietetice">
            <button
              type="button"
              className={`filter-pill ${selectedTags.length === 0 ? "is-active" : ""}`}
              onClick={() => setSelectedTags([])}
              aria-pressed={selectedTags.length === 0}
            >
              Toate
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
            <Empty title="Niciun preparat nu corespunde filtrelor selectate.">
              <button type="button" className="link" onClick={() => setSelectedTags([])}>
                Resetează filtrele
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
                        <div className="dish__tags" aria-label="Etichete dietetice">
                          {item.dietaryTags.map((tag) => (
                            <span key={tag} className="badge badge--done">
                              {tag}
                            </span>
                          ))}
                        </div>
                      )}
                      {hasAllergens && (
                        <p className="dish__allergens">
                          Conține:{" "}
                          {standardAllergens.map((a, idx) => {
                            const label = allergenLabel(a).toLowerCase();
                            const isMine = myAllergies.has(a) || myCustomAllergies.has(label);
                            return (
                              <span key={`std-${a}`}>
                                {idx > 0 && ", "}
                                {isMine ? (
                                  <strong className="dish__allergen--mine">{label} (alergia ta)</strong>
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
                                  <strong className="dish__allergen--mine">{custom} (alergia ta)</strong>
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
                      <div className="stepper" role="group" aria-label={`Porții ${item.name}`}>
                        <button type="button" onClick={() => setQuantity(item.id, qty - 1)} disabled={qty === 0} aria-label={`Scade o porție de ${item.name}`}>
                          −
                        </button>
                        <output aria-live="polite">{qty}</output>
                        <button type="button" onClick={() => setQuantity(item.id, qty + 1)} disabled={qty >= MAX_PORTIONS} aria-label={`Adaugă o porție de ${item.name}`}>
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
            <legend className="label">Când vii să ridici?</legend>
            <p id="slot-picker-hint" className="hint">
              Alege un interval de 15 minute. Ocuparea se actualizează automat.
            </p>
            {rec && (
              <p className={`slot-reco ${rec.recommended ? "" : "slot-reco--none"}`} role="status">
                <strong>
                  {rec.recommended && <span aria-hidden="true">★ </span>}
                  {rec.reason}
                </strong>
                <span className="slot-reco__how">
                  Bara arată comenzile programate din capacitatea intervalului. Recomandarea ține cont și de cât durează gătitul.
                </span>
              </p>
            )}
            {slotNotice && (
              <Notice tone="warning" onClose={() => setSlotNotice(null)}>
                {slotNotice}
              </Notice>
            )}
            {slotOptions.length === 0 ? (
              <p className="hint">Nu mai sunt intervale disponibile pentru {titleDay}.</p>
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
                              Complet ({cap.bookedCount}/{cap.maxCapacity})
                            </span>
                          ) : isLow ? (
                            <span className="badge badge--soon">
                              {cap.remainingSpots === 1 ? "Ultimul loc" : `Ultimele ${cap.remainingSpots} locuri`}
                            </span>
                          ) : (
                            <span className="badge badge--neutral">{cap.remainingSpots} libere</span>
                          ))}
                      </span>
                      {cap && !isFull && (
                        <span className="slot-card__meta num">
                          {cap.bookedCount} / {cap.maxCapacity} locuri ocupate
                        </span>
                      )}
                      {load && (
                        <span className="slot-load" aria-hidden="true">
                          <span className="slot-load__fill" style={{ width: `${load.loadPercent}%` }} />
                        </span>
                      )}
                      {load?.isRecommended && !isFull && <span className="badge badge--done slot-card__reco">★ Recomandat</span>}
                      {load?.unavailableReason === "NotReadyInTime" && (
                        <span className="slot-card__meta">Prea devreme: comanda nu e gata până atunci</span>
                      )}
                    </label>
                  );
                })}
              </div>
            )}
          </fieldset>

          <div className="checkout" aria-live="polite">
            {error && <Notice tone="error">{error}</Notice>}
            <div className="checkout__row">
              <div>
                <span className="checkout__total">{money(total, currency)}</span>
                <span className="checkout__count">
                  {portions === 0 ? "Nimic ales încă" : `${portions} ${portions === 1 ? "porție" : "porții"}`}
                </span>
              </div>
              <button type="button" className="btn btn--primary" onClick={placeOrder} disabled={busy || portions === 0 || restricted}>
                {busy ? "Se trimite…" : needsAck ? "Confirm și plasez comanda" : "Plasează comanda"}
              </button>
            </div>
            {restricted && (
              <p className="checkout__blocked" role="status">
                Butonul este dezactivat: contul este restricționat
                {restrictedUntilLabel ? ` până la ${restrictedUntilLabel}` : ""} din cauza celor{" "}
                {penalty?.noShowCountLast30Days ?? 3} comenzi neridicate din ultimele 30 de zile.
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
  const count = item.ratingCount ?? 0;
  if (count === 0) return null;
  const evaluari = count === 1 ? "1 evaluare" : `${count} evaluări`;
  if (item.enoughRatings === true && item.smoothedRating != null)
    return (
      <span className="badge badge--soon num" title="Nota medie de la studenți (netezită), din 5">
        ★ {item.smoothedRating.toLocaleString("ro-RO", { minimumFractionDigits: 1, maximumFractionDigits: 1 })}{" "}
        <span className="visually-hidden">din 5</span>({evaluari})
      </span>
    );
  if (item.enoughRatings === false) return <span className="rating-note">prea puține evaluări ({evaluari})</span>;
  if (item.averageRating == null) return null;
  return (
    <span className="badge badge--soon num" title="Rating mediu de la studenți">
      ★ {item.averageRating.toFixed(1)} ({item.ratingCount})
    </span>
  );
}
