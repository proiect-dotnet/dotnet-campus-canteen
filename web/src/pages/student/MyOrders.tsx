import { ChevronRight } from "lucide-react";
import { useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router-dom";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { OrderStatus, type Order } from "../../api/types";
import { useMoney } from "../../i18n/DisplaySettings";
import { Empty, ErrorState, ListSkeleton, Notice } from "../../components/States";
import { StatusBadge } from "../../components/Status";
import { formatTime, friendlyDay, localDateOf } from "../../lib/dates";
import { orderCode } from "../../lib/orderCode";
import { useAsync } from "../../lib/useAsync";
import { ORDERS_HUB, useLiveEvent } from "../../realtime/realtime";
import { PenaltyStatusBanner } from "./PenaltyStatusBanner";

function renderStars(score: number): string {
  const clamped = Math.max(1, Math.min(5, Math.round(score)));
  return "★".repeat(clamped) + "☆".repeat(5 - clamped);
}

function OrderFeedbackBox({
  order,
  onSubmitted,
}: {
  order: Order;
  onSubmitted: () => Promise<void>;
}) {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);
  const [score, setScore] = useState(5);
  const [comment, setComment] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (order.status !== OrderStatus.PickedUp) {
    return null;
  }

  if (order.hasFeedback && order.feedback) {
    return (
      <div className="order-feedback order-feedback--done">
        <span className="order-feedback__stars" aria-label={t("myOrders.ratingAria", { score: order.feedback.score })}>
          {renderStars(order.feedback.score)}
        </span>
        <span className="num order-feedback__score">{t("myOrders.feedbackScore", { score: order.feedback.score })}</span>
        {order.feedback.comment && <span className="order-feedback__comment">„{order.feedback.comment}”</span>}
      </div>
    );
  }

  if (!open) {
    return (
      <div className="order-feedback">
        <button
          type="button"
          className="btn btn--secondary btn--small"
          onClick={() => {
            setOpen(true);
            setError(null);
          }}
        >
          {t("myOrders.rate")}
        </button>
      </div>
    );
  }

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api.student.submitFeedback(order.id, score, comment);
      setOpen(false);
      await onSubmitted();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="order-feedback-form" onSubmit={submit} noValidate>
      <div className="star-picker" role="group" aria-label={t("feedback.chooseStars")}>
        {[1, 2, 3, 4, 5].map((value) => (
          <button
            key={value}
            type="button"
            className={`star-btn ${value <= score ? "is-active" : ""}`}
            aria-label={t(value === 1 ? "feedback.starOne" : "feedback.starOther", { count: value })}
            aria-pressed={score === value}
            onClick={() => setScore(value)}
          >
            ★
          </button>
        ))}
        <span className="num star-picker__label">{t("myOrders.feedbackScore", { score })}</span>
      </div>
      <input
        type="text"
        value={comment}
        maxLength={500}
        placeholder={t("feedback.commentPlaceholder")}
        aria-label={t("feedback.commentAria")}
        onChange={(e) => setComment(e.target.value)}
      />
      {error && <Notice tone="error">{error}</Notice>}
      <div className="order-feedback-form__actions">
        <button type="submit" className="btn btn--primary btn--small" disabled={busy}>
          {busy ? t("common.sending") : t("feedback.submit")}
        </button>
        <button type="button" className="link link--small" onClick={() => setOpen(false)} disabled={busy}>
          {t("common.cancel")}
        </button>
      </div>
    </form>
  );
}

export function MyOrders() {
  const { t } = useTranslation();
  const money = useMoney();
  const data = useAsync(
    async () => {
      const [orders, items] = await Promise.all([api.student.orders(), api.student.menuItems()]);
      const names = new Map(items.map((i) => [i.id, i.name]));
      const sorted = [...orders].sort((a, b) => +new Date(b.pickupWindow.start) - +new Date(a.pickupWindow.start));
      return { orders: sorted, names };
    },
    [],
    15_000,
  );
  // Live: se reîmprospătează imediat când serverul anunță o schimbare de status (/hubs/orders).
  // Interogarea periodică de mai sus rămâne, pentru când evenimentele nu ajung (de exemplu RabbitMQ oprit).
  useLiveEvent(ORDERS_HUB, "OrderStatusChanged", () => void data.refresh());

  return (
    <section className="narrow">
      <h1 className="h1">{t("myOrders.title")}</h1>
      <PenaltyStatusBanner />
      {data.state.kind === "loading" && <ListSkeleton rows={3} />}
      {data.state.kind === "error" && <ErrorState error={data.state.error} onRetry={data.reload} />}
      {data.state.kind === "ready" && data.state.data.orders.length === 0 && (
        <Empty title={t("myOrders.empty")}>
          <Link to="/student" className="link">
            {t("myOrders.emptyCta")}
          </Link>
        </Empty>
      )}
      {data.state.kind === "ready" && data.state.data.orders.length > 0 && (
        <ul className="order-list">
          {data.state.data.orders.map((o) => {
            const names = data.state.kind === "ready" ? data.state.data.names : new Map<string, string>();
            const summary = o.lines
              .map((l) => t("myOrders.lineSummary", { quantity: l.quantity, name: names.get(l.menuItemId) ?? t("myOrders.fallbackDish") }))
              .join(", ");
            return (
              <li key={o.id} className="order-item">
                <Link to={`/student/comanda/${o.id}`} className="order-row">
                  <span className="order-row__when">
                    <span className="order-row__day">{friendlyDay(localDateOf(o.pickupWindow.start))}</span>
                    <span className="num">{formatTime(o.pickupWindow.start)}</span>
                  </span>
                  <span className="order-row__what">{summary}</span>
                  <span className="order-row__meta">
                    <span className="order-row__code num" aria-label={t("myOrders.pickupCodeAria", { code: orderCode(o.id) })}>
                      {orderCode(o.id)}
                    </span>
                    <StatusBadge status={o.status} />
                    <span className="num">{money(o.total.value, o.total.currency)}</span>
                  </span>
                  <ChevronRight size={18} aria-hidden="true" className="order-row__chevron" />
                </Link>
                <OrderFeedbackBox order={o} onSubmitted={data.refresh} />
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}
