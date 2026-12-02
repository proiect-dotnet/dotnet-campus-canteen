import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { api } from "../../api/client";
import { errorMessage, isAllergenConflict, isNotFound } from "../../api/errors";
import { ACTIVE_STATUSES, STATUS, allergenLabel, money } from "../../api/labels";
import type { MenuItem, Student } from "../../api/types";
import { Empty, ErrorState, Loading, Notice } from "../../components/States";
import {
  friendlyDay,
  formatTime,
  isBeforeCutoff,
  localDateTime,
  pickupSlots,
  slotLabel,
  SLOT_LENGTH,
  today,
  tomorrow,
} from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";
import { Identify } from "./Identify";

// Opțiunea „fără un ingredient" (removedIngredients) e acceptată de POST /orders, dar
// GET /orders nu o mai întoarce, deci bucătăria n-ar vedea-o. Am scos-o intenționat din interfață.
interface Line {
  quantity: number;
}

const MAX_PORTIONS = 10;

export function StudentMenu({ student, onSwitch }: { student: Student; onSwitch: () => void }) {
  const navigate = useNavigate();
  const canOrderToday = isBeforeCutoff();
  const [date, setDate] = useState(canOrderToday ? today() : tomorrow());
  const [slot, setSlot] = useState<number | "">("");
  const [lines, setLines] = useState<Record<string, Line>>({});
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  // Devine true după ce backend-ul a refuzat comanda din cauza alergenilor; următorul click o trimite
  // cu acknowledgeAllergens = true (backend-ul decide, interfața doar cere confirmarea).
  const [needsAck, setNeedsAck] = useState(false);
  const myAllergies = new Set(student.allergies ?? []);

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

  // Dacă statusul nu se poate citi, nu blocăm nimic: backend-ul verifică oricum la plasare.
  const penalty = useAsync(() => api.student.penaltyStatus(student.id).catch(() => null), [student.id]);
  const restricted = penalty.state.kind === "ready" && penalty.state.data?.isRestricted === true;

  const active = useAsync(
    async () => (await api.student.orders(student.id)).filter((o) => ACTIVE_STATUSES.includes(o.status)),
    [student.id],
  );

  const slots = pickupSlots(date);
  const items = menu.state.kind === "ready" ? menu.state.data : [];
  const chosen = items.filter((i) => (lines[i.id]?.quantity ?? 0) > 0);
  const total = chosen.reduce((sum, i) => sum + i.price * lines[i.id].quantity, 0);
  const portions = chosen.reduce((sum, i) => sum + lines[i.id].quantity, 0);
  const currency = chosen[0]?.currency ?? items[0]?.currency ?? 0;

  function changeDay(next: string) {
    setDate(next);
    setSlot("");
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
    if (slot === "") return setError("Alege intervalul în care vii să ridici comanda.");
    setBusy(true);
    setError(null);
    try {
      const order = await api.student.placeOrder({
        studentId: student.id,
        pickupWindow: { start: localDateTime(date, slot), end: localDateTime(date, slot + SLOT_LENGTH) },
        lines: chosen.map((i) => ({ menuItemId: i.id, quantity: lines[i.id].quantity })),
        acknowledgeAllergens: needsAck,
      });
      navigate(`/student/comanda/${order.id}`, { state: { justPlaced: true } });
    } catch (err) {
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
      <div className="student__who">
        <span>
          Comanzi ca <strong>{student.firstName} {student.lastName}</strong>
        </span>
        <button type="button" className="link" onClick={onSwitch}>
          Schimbă studentul
        </button>
      </div>

      {active.state.kind === "ready" && active.state.data.length > 0 && (
        <Link className="active-order" to={`/student/comanda/${active.state.data[0].id}`}>
          <span>
            Ai o comandă în lucru: <strong>{STATUS[active.state.data[0].status].label}</strong>, ridicare la{" "}
            {formatTime(active.state.data[0].pickupWindow.start)}
          </span>
          <span aria-hidden="true">→</span>
        </Link>
      )}

      {restricted && penalty.state.kind === "ready" && penalty.state.data && (
        <Notice tone="error">
          Nu poți plasa comenzi deocamdată: ai {penalty.state.data.noShowCountLast30Days} comenzi neridicate în
          ultimele 30 de zile.
          {penalty.state.data.restrictedUntil &&
            ` Restricția se termină pe ${new Date(penalty.state.data.restrictedUntil).toLocaleString("ro-RO", {
              day: "numeric",
              month: "long",
              hour: "2-digit",
              minute: "2-digit",
            })}.`}
        </Notice>
      )}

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
          <ul className="dish-list">
            {items.map((item) => {
              const qty = lines[item.id]?.quantity ?? 0;
              return (
                <li key={item.id} className={`dish ${qty > 0 ? "dish--chosen" : ""}`}>
                  <div className="dish__main">
                    <h2 className="dish__name">{item.name}</h2>
                    {item.description && <p className="dish__desc">{item.description}</p>}
                    {item.allergens && item.allergens.length > 0 && (
                      <p className="dish__allergens">
                        Conține:{" "}
                        {item.allergens.map((a, idx) => (
                          <span key={a}>
                            {idx > 0 && ", "}
                            {myAllergies.has(a) ? (
                              <strong className="dish__allergen--mine">
                                {allergenLabel(a).toLowerCase()} (alergia ta)
                              </strong>
                            ) : (
                              allergenLabel(a).toLowerCase()
                            )}
                          </span>
                        ))}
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

          <div className="field">
            <label htmlFor="slot">Când vii să ridici?</label>
            <select id="slot" value={slot} onChange={(e) => setSlot(e.target.value === "" ? "" : Number(e.target.value))}>
              <option value="">Alege un interval de 15 minute</option>
              {slots.map((m) => (
                <option key={m} value={m}>
                  {slotLabel(m)}
                </option>
              ))}
            </select>
          </div>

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
          </div>
        </>
      )}
    </section>
  );
}

/** Pagina /student: întâi identificare, apoi meniul. */
export function StudentHome({
  studentId,
  onIdentified,
  onSwitch,
}: {
  studentId: string | null;
  onIdentified: (id: string) => void;
  onSwitch: () => void;
}) {
  const student = useAsync(async () => (studentId ? api.student.byId(studentId) : null), [studentId]);

  if (!studentId) return <Identify onIdentified={onIdentified} />;
  if (student.state.kind === "loading") return <Loading />;
  if (student.state.kind === "error") {
    if (isNotFound(student.state.error)) return <Identify onIdentified={onIdentified} />;
    return <ErrorState error={student.state.error} onRetry={student.reload} />;
  }
  if (!student.state.data) return <Identify onIdentified={onIdentified} />;
  return <StudentMenu student={student.state.data} onSwitch={onSwitch} />;
}
