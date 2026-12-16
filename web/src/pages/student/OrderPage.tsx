import { ArrowLeft } from "lucide-react";
import { useState, type FormEvent } from "react";
import { Link, useLocation, useParams } from "react-router-dom";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { STATUS, money } from "../../api/labels";
import { OrderStatus, type ReadyTime } from "../../api/types";
import { ReadyTimeline } from "../../components/charts/ReadyTimeline";
import { ErrorState, ListSkeleton, Notice } from "../../components/States";
import { StatusBadge, StatusTrack } from "../../components/Status";
import { formatTime, friendlyDay, localDateOf } from "../../lib/dates";
import { orderCode } from "../../lib/orderCode";
import { useAsync } from "../../lib/useAsync";
import { ORDERS_HUB, useLiveEvent } from "../../realtime/realtime";

/** Estimarea ML (GET /me/orders/{id}/ready-time) sau, dacă lipsește, motivul. */
function Estimate({ status, ready }: { status: OrderStatus; ready: ReadyTime }) {
  if (status === OrderStatus.Placed) {
    return <p className="hint">Estimarea de timp apare după ce bucătăria confirmă comanda.</p>;
  }
  if (status === OrderStatus.Cooking || status === OrderStatus.AlmostReady) {
    if (ready.confirmedAt && ready.estimatedReadyFrom && ready.estimatedReadyTo) {
      return <ReadyTimeline confirmedAt={ready.confirmedAt} from={ready.estimatedReadyFrom} to={ready.estimatedReadyTo} />;
    }
    return <p className="hint">Nu avem o estimare pentru această comandă. Statusul se actualizează singur.</p>;
  }
  if (status === OrderStatus.Ready) return <p className="estimate-done">Comanda te așteaptă la ghișeu.</p>;
  return null;
}

export function OrderPage() {
  const { id = "" } = useParams();
  const location = useLocation();
  const justPlaced = (location.state as { justPlaced?: boolean } | null)?.justPlaced ?? false;
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [fbScore, setFbScore] = useState(5);
  const [fbComment, setFbComment] = useState("");
  const [fbBusy, setFbBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(
    justPlaced ? { tone: "success", text: "Comanda a fost plasată." } : null,
  );

  // Se reîmprospătează la 10 secunde: „Aproape gata" e setat automat de server.
  const data = useAsync(
    async () => {
      const [order, ready, items] = await Promise.all([api.student.order(id), api.student.readyTime(id), api.student.menuItems()]);
      return { order, ready, names: new Map(items.map((i) => [i.id, i.name])) };
    },
    [id],
    10_000,
  );
  // Live: se reîmprospătează imediat când serverul anunță o schimbare de status (/hubs/orders).
  // Interogarea periodică de mai sus rămâne, pentru când evenimentele nu ajung (de exemplu RabbitMQ oprit).
  useLiveEvent(ORDERS_HUB, "OrderStatusChanged", () => void data.refresh());

  async function cancel() {
    setBusy(true);
    try {
      await api.student.cancel(id);
      setNotice({ tone: "success", text: "Comanda a fost anulată." });
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err, "cancelOrder") });
    } finally {
      setConfirming(false);
      setBusy(false);
      await data.refresh();
    }
  }

  async function submitFeedback(e: FormEvent) {
    e.preventDefault();
    setFbBusy(true);
    try {
      await api.student.submitFeedback(id, fbScore, fbComment);
      setNotice({ tone: "success", text: "Mulțumim! Evaluarea ta a fost trimisă." });
      await data.refresh();
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err) });
    } finally {
      setFbBusy(false);
    }
  }

  const back = (
    <p className="eyebrow">
      <Link to="/student/comenzi" className="link link--icon">
        <ArrowLeft size={16} aria-hidden="true" /> Comenzile mele
      </Link>
    </p>
  );

  if (data.state.kind === "loading")
    return (
      <section className="narrow">
        {back}
        <ListSkeleton rows={2} />
      </section>
    );
  if (data.state.kind === "error")
    return (
      <section className="narrow">
        {back}
        <ErrorState error={data.state.error} onRetry={data.reload} />
      </section>
    );

  const { order, ready, names } = data.state.data;
  const status = order.status;
  const info = STATUS[status];
  const day = friendlyDay(localDateOf(order.pickupWindow.start));
  const window = `${formatTime(order.pickupWindow.start)}–${formatTime(order.pickupWindow.end)}`;
  const inTrack = status !== OrderStatus.Cancelled && status !== OrderStatus.NoShow;

  return (
    <section className="narrow">
      {back}
      <h1 className="h1">Comanda ta</h1>
      <p className="lead">
        Ridicare {day}, între <strong className="num">{window}</strong>
      </p>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      <div className="pickup-code">
        <span className="pickup-code__label">Cod ridicare</span>
        <span className="pickup-code__value num">{orderCode(order.id)}</span>
        <span className="pickup-code__hint">Arată-l la ghișeu ca să-ți găsim comanda.</span>
      </div>

      <div className="panel order-status" aria-live="polite">
        {inTrack && <StatusTrack status={status} />}
        <p className="order-status__now">
          <StatusBadge status={status} /> <span className="muted">{info.hint}</span>
        </p>
        <Estimate status={status} ready={ready} />
      </div>

      <h2 className="h2">Ce ai comandat</h2>
      <ul className="receipt">
        {order.lines.map((line) => (
          <li key={line.menuItemId} className="receipt__row">
            <span>
              <span className="num">{line.quantity}×</span> {names.get(line.menuItemId) ?? "Fel scos din catalog"}
            </span>
            <span className="num">{money(line.unitPrice * line.quantity, line.currency)}</span>
          </li>
        ))}
        <li className="receipt__row receipt__row--total">
          <span>Total</span>
          <span className="num">{money(order.total.value, order.total.currency)}</span>
        </li>
      </ul>

      {status === OrderStatus.PickedUp && (
        <section className="secondary-actions panel" aria-label="Evaluare comandă">
          {order.hasFeedback && order.feedback ? (
            <div className="order-feedback order-feedback--done">
              <span className="order-feedback__stars" aria-label={`Evaluare: ${order.feedback.score} din 5 stele`}>
                {"★".repeat(order.feedback.score) + "☆".repeat(5 - order.feedback.score)}
              </span>
              <span className="num order-feedback__score">{order.feedback.score}/5</span>
              {order.feedback.comment && <span className="order-feedback__comment">„{order.feedback.comment}”</span>}
            </div>
          ) : (
            <form className="order-feedback-form" onSubmit={submitFeedback} noValidate>
              <h2 className="h3">Evaluează comanda</h2>
              <div className="star-picker" role="group" aria-label="Alege nota de la 1 la 5 stele">
                {[1, 2, 3, 4, 5].map((value) => (
                  <button
                    key={value}
                    type="button"
                    className={`star-btn ${value <= fbScore ? "is-active" : ""}`}
                    aria-label={`${value} ${value === 1 ? "stea" : "stele"}`}
                    aria-pressed={fbScore === value}
                    onClick={() => setFbScore(value)}
                  >
                    ★
                  </button>
                ))}
                <span className="num star-picker__label">{fbScore}/5</span>
              </div>
              <input
                type="text"
                value={fbComment}
                maxLength={500}
                placeholder="Comentariu opțional..."
                aria-label="Comentariu opțional"
                onChange={(e) => setFbComment(e.target.value)}
              />
              <div className="order-feedback-form__actions">
                <button type="submit" className="btn btn--primary btn--small" disabled={fbBusy}>
                  {fbBusy ? "Se trimite…" : "Trimite evaluarea"}
                </button>
              </div>
            </form>
          )}
        </section>
      )}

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
