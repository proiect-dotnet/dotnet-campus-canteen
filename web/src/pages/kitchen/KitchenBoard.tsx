import { useState } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { STATUS } from "../../api/labels";
import { OrderStatus, type Order } from "../../api/types";
import { ErrorState, ListSkeleton, Notice } from "../../components/States";
import { RecentFeedbackPanel } from "../../components/RecentFeedbackPanel";
import { formatTime, friendlyDay, isCompleteDate, localDateOf, today } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";
import { OfferClaimsPanel } from "./OfferClaimsPanel";

type Action = { label: string; run: (id: string) => Promise<unknown>; done: string };

/** Un singur pas următor pe fiecare coloană (tranzițiile din Domain/Orders/Order.cs). */
const COLUMNS: { status: OrderStatus; title: string; next?: Action }[] = [
  {
    status: OrderStatus.Placed,
    title: "Plasate",
    next: { label: "Confirmă", run: api.kitchen.confirm, done: "Comanda a intrat la gătit." },
  },
  {
    status: OrderStatus.Cooking,
    title: "Se gătesc",
    next: { label: "Gata", run: api.kitchen.ready, done: "Comanda e gata de ridicat." },
  },
  {
    status: OrderStatus.AlmostReady,
    title: "Aproape gata",
    next: { label: "Gata", run: api.kitchen.ready, done: "Comanda e gata de ridicat." },
  },
  {
    status: OrderStatus.Ready,
    title: "Gata de ridicat",
    next: { label: "Ridicată", run: api.kitchen.pickedUp, done: "Comanda a fost ridicată." },
  },
];

const shortCode = (id: string) => `#${id.slice(-4).toUpperCase()}`;

export function KitchenBoard() {
  const [date, setDate] = useState(today());
  const [busyId, setBusyId] = useState<string | null>(null);
  // „Neridicată" e ireversibil și contează la restricția studentului: cere o confirmare.
  const [noShowId, setNoShowId] = useState<string | null>(null);
  const [confirmExpired, setConfirmExpired] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  // Reîmprospătare la 10 s: „Aproape gata" e setat automat de server (la 30 s).
  const data = useAsync(
    async () => {
      const [orders, items] = await Promise.all([api.kitchen.orders(), api.kitchen.menuItems()]);
      const ofDay = orders
        .filter((o) => localDateOf(o.pickupWindow.start) === date)
        .sort((a, b) => +new Date(a.pickupWindow.start) - +new Date(b.pickupWindow.start));
      return { orders: ofDay, names: new Map(items.map((i) => [i.id, i.name])) };
    },
    [date],
    10_000,
  );

  async function act(order: Order, run: (id: string) => Promise<unknown>, done: string) {
    setBusyId(order.id);
    setNoShowId(null);
    setNotice(null);
    try {
      await run(order.id);
      setNotice({ tone: "success", text: `${shortCode(order.id)}: ${done}` });
    } catch (err) {
      setNotice({ tone: "error", text: `${shortCode(order.id)}: ${errorMessage(err, "statusChange")}` });
    } finally {
      await data.refresh();
      setBusyId(null);
    }
  }

  async function processExpired() {
    setConfirmExpired(false);
    setNotice(null);
    try {
      const res = await api.kitchen.processExpired();
      const n = res.markedOrderIds.length;
      setNotice({
        tone: "success",
        text: n === 0 ? "Nu există comenzi expirate de marcat." : `${n} ${n === 1 ? "comandă a fost marcată" : "comenzi au fost marcate"} ca neridicate.`,
      });
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err) });
    }
    await data.refresh();
  }

  const now = Date.now();

  return (
    <section>
      <div className="toolbar">
        <div>
          <h1 className="h1">Comenzi pentru {friendlyDay(date)}</h1>
          <p className="refresh-note">Lista se actualizează singură la fiecare 10 secunde.</p>
        </div>
        <div className="inline-controls">
          <div className="field">
            <label htmlFor="board-date">Ziua ridicării</label>
            <input id="board-date" type="date" value={date} onChange={(e) => isCompleteDate(e.target.value) && setDate(e.target.value)} />
          </div>
        </div>
      </div>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      <OfferClaimsPanel />

      {data.state.kind === "loading" && <ListSkeleton rows={4} label="Se încarcă comenzile…" />}
      {data.state.kind === "error" && <ErrorState error={data.state.error} onRetry={data.reload} />}
      {data.state.kind === "ready" && (
        <>
          <div className="board">
            {COLUMNS.map((col) => {
              const list = data.state.kind === "ready" ? data.state.data.orders.filter((o) => o.status === col.status) : [];
              const names = data.state.kind === "ready" ? data.state.data.names : new Map<string, string>();
              return (
                <section key={col.status} className="column" aria-labelledby={`col-${col.status}`}>
                  <header className="column__head">
                    <h2 id={`col-${col.status}`} className="column__title">
                      {col.title}
                    </h2>
                    <span className="column__count" aria-label={`${list.length} comenzi`}>
                      {list.length}
                    </span>
                  </header>
                  {list.length === 0 ? (
                    <p className="column__empty">Nicio comandă aici.</p>
                  ) : (
                    <ul>
                      {list.map((o) => {
                        const late = col.status === OrderStatus.Ready && +new Date(o.pickupWindow.end) < now;
                        return (
                          <li key={o.id} className={`ticket ${late ? "ticket--late" : ""}`}>
                            <div className="ticket__top">
                              <span className="ticket__time">
                                {formatTime(o.pickupWindow.start)}–{formatTime(o.pickupWindow.end)}
                              </span>
                              <span className="ticket__code">{shortCode(o.id)}</span>
                            </div>
                            <ul className="ticket__lines">
                              {o.lines.map((l) => (
                                <li key={l.menuItemId}>
                                  <strong className="num">{l.quantity}×</strong> {names.get(l.menuItemId) ?? "Fel necunoscut"}
                                </li>
                              ))}
                            </ul>
                            <div className="ticket__actions">
                              {col.next && (
                                <button
                                  type="button"
                                  className="btn btn--primary"
                                  disabled={busyId === o.id}
                                  onClick={() => act(o, col.next!.run, col.next!.done)}
                                >
                                  {busyId === o.id ? "…" : col.next.label}
                                </button>
                              )}
                              {/* API-ul permite no-show din orice status activ; în interfață îl arătăm
                                  doar pentru comenzile gata, ca să nu fie apăsat din greșeală. */}
                              {col.status === OrderStatus.Ready &&
                                (noShowId === o.id ? (
                                  <span className="confirm confirm--inline" role="group" aria-label="Confirmă: comanda nu a fost ridicată">
                                    <span>Nu a venit?</span>
                                    <button
                                      type="button"
                                      className="btn btn--danger btn--small"
                                      disabled={busyId === o.id}
                                      onClick={() => act(o, api.kitchen.noShow, "marcată ca neridicată.")}
                                    >
                                      Da, neridicată
                                    </button>
                                    <button type="button" className="link" onClick={() => setNoShowId(null)}>
                                      Nu
                                    </button>
                                  </span>
                                ) : (
                                  <button type="button" className="link link--muted" disabled={busyId === o.id} onClick={() => setNoShowId(o.id)}>
                                    Neridicată
                                  </button>
                                ))}
                            </div>
                          </li>
                        );
                      })}
                    </ul>
                  )}
                </section>
              );
            })}
          </div>

          <div className="board-footer">
            <div className="board-footer__counts">
              {[OrderStatus.PickedUp, OrderStatus.NoShow, OrderStatus.Cancelled].map((s) => (
                <span key={s}>
                  {STATUS[s].label}:{" "}
                  <strong className="num">{data.state.kind === "ready" ? data.state.data.orders.filter((o) => o.status === s).length : 0}</strong>
                </span>
              ))}
            </div>
            {confirmExpired ? (
              <span className="confirm confirm--inline" role="group" aria-label="Confirmă marcarea comenzilor expirate">
                <span>Toate comenzile cu fereastra trecută devin „Neridicate". Continui?</span>
                <button type="button" className="btn btn--danger btn--small" onClick={processExpired}>
                  Da, marchează
                </button>
                <button type="button" className="link" onClick={() => setConfirmExpired(false)}>
                  Nu
                </button>
              </span>
            ) : (
              <button type="button" className="link link--small link--muted" onClick={() => setConfirmExpired(true)}>
                Marchează ca neridicate comenzile cu fereastra expirată
              </button>
            )}
          </div>
        </>
      )}

      <RecentFeedbackPanel limit={5} />
    </section>
  );
}
