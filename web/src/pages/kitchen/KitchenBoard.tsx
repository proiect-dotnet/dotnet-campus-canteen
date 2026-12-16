import { useState } from "react";
import { useTranslation } from "react-i18next";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { statusLabel, type Translate } from "../../api/labels";
import { OrderStatus, type Order } from "../../api/types";
import { ErrorState, ListSkeleton, Notice } from "../../components/States";
import { RecentFeedbackPanel } from "../../components/RecentFeedbackPanel";
import { formatTime, friendlyDay, isCompleteDate, localDateOf, today } from "../../lib/dates";
import { orderCode } from "../../lib/orderCode";
import { useAsync } from "../../lib/useAsync";
import { OfferClaimsPanel } from "./OfferClaimsPanel";

type Action = { labelKey: string; run: (id: string) => Promise<unknown>; doneKey: string };

/** Un singur pas următor pe fiecare coloană (tranzițiile din Domain/Orders/Order.cs). */
const COLUMNS: { status: OrderStatus; titleKey: string; next?: Action }[] = [
  {
    status: OrderStatus.Placed,
    titleKey: "kitchenBoard.colPlaced",
    next: { labelKey: "kitchenBoard.actionConfirm", run: api.kitchen.confirm, doneKey: "kitchenBoard.actionConfirmDone" },
  },
  {
    status: OrderStatus.Cooking,
    titleKey: "kitchenBoard.colCooking",
    next: { labelKey: "kitchenBoard.actionReady", run: api.kitchen.ready, doneKey: "kitchenBoard.actionReadyDone" },
  },
  {
    status: OrderStatus.AlmostReady,
    titleKey: "kitchenBoard.colAlmostReady",
    next: { labelKey: "kitchenBoard.actionReady", run: api.kitchen.ready, doneKey: "kitchenBoard.actionReadyDone" },
  },
  {
    status: OrderStatus.Ready,
    titleKey: "kitchenBoard.colReady",
    next: { labelKey: "kitchenBoard.actionPickedUp", run: api.kitchen.pickedUp, doneKey: "kitchenBoard.actionPickedUpDone" },
  },
];

export function KitchenBoard() {
  const { t } = useTranslation();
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
      setNotice({ tone: "success", text: `${orderCode(order.id)}: ${done}` });
    } catch (err) {
      setNotice({ tone: "error", text: `${orderCode(order.id)}: ${errorMessage(err, "statusChange")}` });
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
        text: n === 0 ? t("kitchenBoard.expiredNone") : n === 1 ? t("kitchenBoard.expiredMarkedOne", { count: n }) : t("kitchenBoard.expiredMarkedMany", { count: n }),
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
          <h1 className="h1">{t("kitchenBoard.title", { day: friendlyDay(date) })}</h1>
          <p className="refresh-note">{t("kitchenBoard.refreshNote")}</p>
        </div>
        <div className="inline-controls">
          <div className="field">
            <label htmlFor="board-date">{t("kitchenBoard.pickupDay")}</label>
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

      {data.state.kind === "loading" && <ListSkeleton rows={4} label={t("kitchenBoard.loading")} />}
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
                      {t(col.titleKey)}
                    </h2>
                    <span className="column__count" aria-label={t("kitchenBoard.ordersCountAria", { count: list.length })}>
                      {list.length}
                    </span>
                  </header>
                  {list.length === 0 ? (
                    <p className="column__empty">{t("kitchenBoard.columnEmpty")}</p>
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
                              <span className="ticket__code">{orderCode(o.id)}</span>
                            </div>
                            <ul className="ticket__lines">
                              {o.lines.map((l) => (
                                <li key={l.menuItemId}>
                                  <strong className="num">{l.quantity}×</strong> {names.get(l.menuItemId) ?? t("kitchenBoard.unknownDish")}
                                </li>
                              ))}
                            </ul>
                            <div className="ticket__actions">
                              {col.next && (
                                <button
                                  type="button"
                                  className="btn btn--primary"
                                  disabled={busyId === o.id}
                                  onClick={() => act(o, col.next!.run, t(col.next!.doneKey))}
                                >
                                  {busyId === o.id ? "…" : t(col.next.labelKey)}
                                </button>
                              )}
                              {/* API-ul permite no-show din orice status activ; în interfață îl arătăm
                                  doar pentru comenzile gata, ca să nu fie apăsat din greșeală. */}
                              {col.status === OrderStatus.Ready &&
                                (noShowId === o.id ? (
                                  <span className="confirm confirm--inline" role="group" aria-label={t("kitchenBoard.noShowConfirmLabel")}>
                                    <span>{t("kitchenBoard.noShowQuestion")}</span>
                                    <button
                                      type="button"
                                      className="btn btn--danger btn--small"
                                      disabled={busyId === o.id}
                                      onClick={() => act(o, api.kitchen.noShow, t("kitchenBoard.noShowDone"))}
                                    >
                                      {t("kitchenBoard.noShowYes")}
                                    </button>
                                    <button type="button" className="link" onClick={() => setNoShowId(null)}>
                                      {t("kitchenBoard.no")}
                                    </button>
                                  </span>
                                ) : (
                                  <button type="button" className="link link--muted" disabled={busyId === o.id} onClick={() => setNoShowId(o.id)}>
                                    {t("kitchenBoard.noShow")}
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
                  {statusLabel(t as Translate, s)}:{" "}
                  <strong className="num">{data.state.kind === "ready" ? data.state.data.orders.filter((o) => o.status === s).length : 0}</strong>
                </span>
              ))}
            </div>
            {confirmExpired ? (
              <span className="confirm confirm--inline" role="group" aria-label={t("kitchenBoard.expiredConfirmLabel")}>
                <span>{t("kitchenBoard.expiredConfirmQuestion")}</span>
                <button type="button" className="btn btn--danger btn--small" onClick={processExpired}>
                  {t("kitchenBoard.expiredConfirmYes")}
                </button>
                <button type="button" className="link" onClick={() => setConfirmExpired(false)}>
                  {t("kitchenBoard.no")}
                </button>
              </span>
            ) : (
              <button type="button" className="link link--small link--muted" onClick={() => setConfirmExpired(true)}>
                {t("kitchenBoard.expiredTrigger")}
              </button>
            )}
          </div>
        </>
      )}

      <RecentFeedbackPanel limit={5} />
    </section>
  );
}
