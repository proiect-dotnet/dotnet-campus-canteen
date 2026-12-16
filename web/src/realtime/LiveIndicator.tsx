import type { LiveStatus } from "./realtime";
import "../styles/live.css";

const TEXT: Record<LiveStatus, string> = {
  connected: "Actualizare live",
  connecting: "Se conectează…",
  reconnecting: "Se reconectează…",
  offline: "Fără conexiune live, se reîmprospătează periodic",
};

/** Indicator discret al conexiunii live. Textul spune starea, culoarea doar o întărește. */
export function LiveIndicator({ status }: { status: LiveStatus }) {
  return (
    <span className={`live-pill live-pill--${status}`} role="status">
      <span className="live-pill__dot" aria-hidden="true" />
      {TEXT[status]}
    </span>
  );
}
