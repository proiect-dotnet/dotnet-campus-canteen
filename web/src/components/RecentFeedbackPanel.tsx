import { api } from "../api/client";
import { formatTime, friendlyDay, localDateOf } from "../lib/dates";
import { useAsync } from "../lib/useAsync";
import { ErrorState, ListSkeleton } from "./States";

function renderStars(score: number): string {
  const clamped = Math.max(1, Math.min(5, Math.round(score)));
  return "★".repeat(clamped) + "☆".repeat(5 - clamped);
}

/** Secțiune compactă cu feedback-urile recente ale studenților (Bucătărie / Admin). */
export function RecentFeedbackPanel({ limit = 5 }: { limit?: number }) {
  const feedback = useAsync(() => api.kitchen.feedback(limit), [limit], 20_000);

  return (
    <section className="panel feedback-panel" aria-labelledby="recent-feedback-title">
      <div className="split__title">
        <h2 id="recent-feedback-title" className="h2">
          Feedback recent de la studenți
        </h2>
        {feedback.state.kind === "ready" && feedback.state.data.totalCount > 0 && feedback.state.data.averageScore !== null && (
          <span className="badge badge--soon num">
            ★ {feedback.state.data.averageScore.toFixed(1)} ({feedback.state.data.totalCount})
          </span>
        )}
      </div>

      {feedback.state.kind === "loading" && <ListSkeleton rows={2} label="Se încarcă evaluările…" />}
      {feedback.state.kind === "error" && <ErrorState error={feedback.state.error} onRetry={feedback.reload} />}
      {feedback.state.kind === "ready" && feedback.state.data.items.length === 0 && (
        <p className="hint">Încă nu există evaluări de la studenți pentru comenzile ridicate.</p>
      )}
      {feedback.state.kind === "ready" && feedback.state.data.items.length > 0 && (
        <ul className="rows rows--bordered">
          {feedback.state.data.items.map((item) => (
            <li key={item.id} className="row feedback-row">
              <div className="row__main">
                <div className="feedback-row__top">
                  <span className="feedback-stars" aria-label={`${item.score} din 5 stele`}>
                    {renderStars(item.score)}
                  </span>
                  <strong className="num">{item.score}/5</strong>
                  {item.menuItemNames.length > 0 && (
                    <span className="feedback-row__dishes">{item.menuItemNames.join(", ")}</span>
                  )}
                </div>
                {item.comment && <p className="feedback-row__comment">„{item.comment}”</p>}
                <span className="row__sub">
                  {item.studentName} · {friendlyDay(localDateOf(item.createdAt))}, {formatTime(item.createdAt)}
                </span>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
