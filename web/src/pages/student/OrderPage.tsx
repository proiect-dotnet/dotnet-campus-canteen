import { ArrowLeft } from "lucide-react";
import { useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { Link, useLocation, useParams, useSearchParams } from "react-router-dom";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { statusHint } from "../../api/labels";
import { OrderStatus, PaymentMethod, type ReadyTime } from "../../api/types";
import { useMoney } from "../../i18n/DisplaySettings";
import { ReadyTimeline } from "../../components/charts/ReadyTimeline";
import { ErrorState, ListSkeleton, Notice } from "../../components/States";
import { StatusBadge, StatusTrack } from "../../components/Status";
import { formatTime, friendlyDay, localDateOf } from "../../lib/dates";
import { orderCode } from "../../lib/orderCode";
import { useAsync } from "../../lib/useAsync";
import { ORDERS_HUB, useLiveEvent } from "../../realtime/realtime";

/** Estimarea ML (GET /me/orders/{id}/ready-time) sau, dacă lipsește, motivul. */
function Estimate({ status, ready }: { status: OrderStatus; ready: ReadyTime }) {
  const { t } = useTranslation();
  if (status === OrderStatus.Placed) {
    return <p className="hint">{t("order.estimateAfterConfirm")}</p>;
  }
  if (status === OrderStatus.Cooking || status === OrderStatus.AlmostReady) {
    if (ready.confirmedAt && ready.estimatedReadyFrom && ready.estimatedReadyTo) {
      return <ReadyTimeline confirmedAt={ready.confirmedAt} from={ready.estimatedReadyFrom} to={ready.estimatedReadyTo} />;
    }
    return <p className="hint">{t("order.estimateMissing")}</p>;
  }
  if (status === OrderStatus.Ready) return <p className="estimate-done">{t("order.estimateReady")}</p>;
  return null;
}

export function OrderPage() {
  const { t } = useTranslation();
  const money = useMoney();
  const { id = "" } = useParams();
  const location = useLocation();
  const [searchParams] = useSearchParams();
  // Revenire dintr-un redirect Stripe (ex. 3DS): Stripe adaugă redirect_status la return_url.
  // „succeeded"/"processing" → tratăm ca plată inițiată; webhook-ul mută comanda în Placed,
  // iar polling-ul/live-ul de mai jos reflectă statusul final. „failed" → mesaj de reîncercare.
  const redirectStatus = searchParams.get("redirect_status");
  const justPlaced = (location.state as { justPlaced?: boolean } | null)?.justPlaced ?? false;
  const navState = location.state as
    | { justPlaced?: boolean; paidCash?: boolean; justPaid?: boolean; justAbandoned?: boolean }
    | null;
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [fbScore, setFbScore] = useState(5);
  const [fbComment, setFbComment] = useState("");
  const [fbBusy, setFbBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(
    navState?.justPaid
      ? { tone: "success", text: t("checkout.paidNotice") }
      : navState?.justAbandoned
        ? { tone: "error", text: t("checkout.canceled") }
        : navState?.paidCash
          ? { tone: "success", text: t("checkout.cashPlacedNotice") }
          : redirectStatus === "succeeded"
            ? { tone: "success", text: t("checkout.paidNotice") }
            : redirectStatus === "processing"
              ? { tone: "success", text: t("checkout.returnedProcessing") }
              : redirectStatus === "failed"
                ? { tone: "error", text: t("checkout.failed") }
                : justPlaced
                  ? { tone: "success", text: t("order.placedNotice") }
                  : null,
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
      setNotice({ tone: "success", text: t("order.cancelledNotice") });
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
      setNotice({ tone: "success", text: t("order.feedbackThanks") });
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
        <ArrowLeft size={16} aria-hidden="true" /> {t("order.back")}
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
  const day = friendlyDay(localDateOf(order.pickupWindow.start));
  const window = `${formatTime(order.pickupWindow.start)}–${formatTime(order.pickupWindow.end)}`;
  const inTrack = status !== OrderStatus.Cancelled && status !== OrderStatus.NoShow && status !== OrderStatus.AwaitingPayment;

  return (
    <section className="narrow">
      {back}
      <h1 className="h1">{t("order.title")}</h1>
      <p className="lead">
        {t("order.pickupLead", { day })} <strong className="num">{window}</strong>
      </p>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      <div className="pickup-code">
        <span className="pickup-code__label">{t("order.pickupCodeLabel")}</span>
        <span className="pickup-code__value num">{orderCode(order.id)}</span>
        <span className="pickup-code__hint">{t("order.pickupCodeHint")}</span>
      </div>

      <div className="panel order-status" aria-live="polite">
        {inTrack && <StatusTrack status={status} />}
        <p className="order-status__now">
          <StatusBadge status={status} /> <span className="muted">{statusHint(t, status)}</span>
        </p>
        <Estimate status={status} ready={ready} />
      </div>

      {status === OrderStatus.AwaitingPayment && (
        <div className="panel pay-at-pickup pay-at-pickup--await" role="status">
          <p className="pay-at-pickup__title">{t("checkout.awaitingPaymentNote")}</p>
          <Link to={`/student/plata/${order.id}`} className="btn btn--primary btn--small">
            {t("checkout.title")}
          </Link>
        </div>
      )}

      {status === OrderStatus.Placed && order.paymentMethod === PaymentMethod.Cash && (
        <div className="panel pay-at-pickup" role="status">
          <p className="pay-at-pickup__title">💶 {t("checkout.payAtPickup")}</p>
          <p className="hint">{t("checkout.payAtPickupHint")}</p>
        </div>
      )}

      <h2 className="h2">{t("order.whatYouOrdered")}</h2>
      <ul className="receipt">
        {order.lines.map((line) => (
          <li key={line.menuItemId} className="receipt__row">
            <span>
              <span className="num">{line.quantity}×</span> {names.get(line.menuItemId) ?? t("order.removedDish")}
            </span>
            <span className="num">{money(line.unitPrice * line.quantity, line.currency)}</span>
          </li>
        ))}
        <li className="receipt__row receipt__row--total">
          <span>{t("common.total")}</span>
          <span className="num">{money(order.total.value, order.total.currency)}</span>
        </li>
      </ul>

      {status === OrderStatus.PickedUp && (
        <section className="secondary-actions panel" aria-label={t("order.rate")}>
          {order.hasFeedback && order.feedback ? (
            <div className="order-feedback order-feedback--done">
              <span className="order-feedback__stars" aria-label={t("myOrders.ratingAria", { score: order.feedback.score })}>
                {"★".repeat(order.feedback.score) + "☆".repeat(5 - order.feedback.score)}
              </span>
              <span className="num order-feedback__score">{t("myOrders.feedbackScore", { score: order.feedback.score })}</span>
              {order.feedback.comment && <span className="order-feedback__comment">„{order.feedback.comment}”</span>}
            </div>
          ) : (
            <form className="order-feedback-form" onSubmit={submitFeedback} noValidate>
              <h2 className="h3">{t("order.rate")}</h2>
              <div className="star-picker" role="group" aria-label={t("feedback.chooseStars")}>
                {[1, 2, 3, 4, 5].map((value) => (
                  <button
                    key={value}
                    type="button"
                    className={`star-btn ${value <= fbScore ? "is-active" : ""}`}
                    aria-label={t(value === 1 ? "feedback.starOne" : "feedback.starOther", { count: value })}
                    aria-pressed={fbScore === value}
                    onClick={() => setFbScore(value)}
                  >
                    ★
                  </button>
                ))}
                <span className="num star-picker__label">{t("myOrders.feedbackScore", { score: fbScore })}</span>
              </div>
              <input
                type="text"
                value={fbComment}
                maxLength={500}
                placeholder={t("feedback.commentPlaceholder")}
                aria-label={t("feedback.commentAria")}
                onChange={(e) => setFbComment(e.target.value)}
              />
              <div className="order-feedback-form__actions">
                <button type="submit" className="btn btn--primary btn--small" disabled={fbBusy}>
                  {fbBusy ? t("common.sending") : t("feedback.submitRating")}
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
              {t("order.cancel")}
            </button>
          ) : (
            <div className="confirm" role="group" aria-label={t("order.cancelConfirmGroup")}>
              <span>{t("order.cancelConfirmQuestion")}</span>
              <button type="button" className="btn btn--danger" onClick={cancel} disabled={busy}>
                {busy ? t("order.cancelling") : t("order.cancelConfirmYes")}
              </button>
              <button type="button" className="link" onClick={() => setConfirming(false)}>
                {t("order.cancelConfirmNo")}
              </button>
            </div>
          )}
          <p className="hint">{t("order.cancelHint")}</p>
        </div>
      )}
    </section>
  );
}
