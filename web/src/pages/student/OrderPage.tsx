import { useState } from "react";
import { Link, useLocation, useParams } from "react-router-dom";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { STATUS, ingredientLabel, money } from "../../api/labels";
import { OrderStatus } from "../../api/types";
import { ErrorState, Loading, Notice } from "../../components/States";
import { StatusBadge, StatusTrack } from "../../components/Status";
import { formatTime, friendlyDay, localDateOf } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";

export function OrderPage() {
  const { id = "" } = useParams();
  const location = useLocation();
  const justPlaced = (location.state as { justPlaced?: boolean } | null)?.justPlaced ?? false;
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(
    justPlaced ? { tone: "success", text: "Comanda a fost plasată." } : null,
  );

  // Se reîmprospătează la 10 secunde: „Aproape gata" e setat automat de server.
  const data = useAsync(
    async () => {
      const [order, ready, items] = await Promise.all([
        api.student.order(id),
        api.student.readyTime(id),
        api.student.menuItems(),
      ]);
      return { order, ready, names: new Map(items.map((i) => [i.id, i.name])) };
    },
    [id],
    10_000,
  );

  async function cancel() {
    setBusy(true);
    try {
      await api.student.cancel(id);
      setNotice({ tone: "success", text: "Comanda a fost anulată." });
      setConfirming(false);
      await data.refresh();
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err, "cancelOrder") });
      setConfirming(false);
      await data.refresh();
    } finally {
      setBusy(false);
    }
  }

  if (data.state.kind === "loading") return <Loading label="Se încarcă comanda…" />;
  if (data.state.kind === "error") return <ErrorState error={data.state.error} onRetry={data.reload} />;

  const { order, ready, names } = data.state.data;
  const status = order.status;
  const info = STATUS[status];
  const day = friendlyDay(localDateOf(order.pickupWindow.start));
  const window = `${formatTime(order.pickupWindow.start)}–${formatTime(order.pickupWindow.end)}`;
  const inTrack = status !== OrderStatus.Cancelled && status !== OrderStatus.NoShow;

  return (
    <section className="narrow">
      <p className="eyebrow">
        <Link to="/student/comenzi" className="link">
          ← Comenzile mele
        </Link>
      </p>
      <h1 className="h1">Comanda ta</h1>
      <p className="lead">
        Ridicare {day}, între <strong className="num">{window}</strong>
      </p>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      <div className="panel order-status" aria-live="polite">
        {inTrack ? (
          <>
            <StatusTrack status={status} />
            <p className="order-status__now">
              <StatusBadge status={status} /> <span className="muted">{info.hint}</span>
            </p>
            {ready.estimatedReadyFrom && ready.estimatedReadyTo && (status === OrderStatus.Cooking || status === OrderStatus.AlmostReady) && (
              <p className="estimate">
                Estimare: gata între{" "}
                <strong className="num">
                  {formatTime(ready.estimatedReadyFrom)} și {formatTime(ready.estimatedReadyTo)}
                </strong>
              </p>
            )}
            {status === OrderStatus.Placed && (
              <p className="hint">Estimarea de timp apare după ce bucătăria confirmă comanda.</p>
            )}
          </>
        ) : (
          <p className="order-status__now">
            <StatusBadge status={status} /> <span className="muted">{info.hint}</span>
          </p>
        )}
      </div>

      <h2 className="h2">Ce ai comandat</h2>
      <ul className="receipt">
        {order.lines.map((line) => (
          <li key={line.menuItemId} className="receipt__row">
            <span>
              <span className="num">{line.quantity}×</span> {names.get(line.menuItemId) ?? "Fel scos din catalog"}
              {line.removedIngredients && line.removedIngredients.length > 0 && (
                <span className="receipt__note">fără {line.removedIngredients.map((i) => ingredientLabel(i).toLowerCase()).join(", ")}</span>
              )}
            </span>
            <span className="num">{money(line.unitPrice * line.quantity, line.currency)}</span>
          </li>
        ))}
        <li className="receipt__row receipt__row--total">
          <span>Total</span>
          <span className="num">{money(order.total.value, order.total.currency)}</span>
        </li>
      </ul>

      {status === OrderStatus.Placed && (
        <div className="secondary-actions">
          {!confirming ? (
            <button type="button" className="link link--danger" onClick={() => setConfirming(true)}>
              Anulează comanda
            </button>
          ) : (
            <div className="confirm" role="group" aria-label="Confirmă anularea">
              <span>Sigur anulezi comanda?</span>
              <button type="button" className="btn btn--danger" onClick={cancel} disabled={busy}>
                {busy ? "Se anulează…" : "Da, anulează"}
              </button>
              <button type="button" className="link" onClick={() => setConfirming(false)}>
                Nu
              </button>
            </div>
          )}
          <p className="hint">Poți anula doar până confirmă bucătăria (și, pentru azi, doar până la 10:00).</p>
        </div>
      )}
    </section>
  );
}
