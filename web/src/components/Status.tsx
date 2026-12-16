import { useTranslation } from "react-i18next";
import { STATUS, STUDENT_TRACK, statusHint, statusLabel } from "../api/labels";
import { OrderStatus } from "../api/types";

export function StatusBadge({ status }: { status: OrderStatus }) {
  const { t } = useTranslation();
  const info = STATUS[status];
  return (
    <span className={`badge badge--${info.tone}`} title={statusHint(t, status)}>
      <span aria-hidden="true">{info.symbol}</span> {statusLabel(t, status)}
    </span>
  );
}

/** Firul de status: Plasată → Se gătește → Aproape gata → Gata de ridicat → Ridicată. */
export function StatusTrack({ status }: { status: OrderStatus }) {
  const { t } = useTranslation();
  // „Ridicată" e ultimul pas: când e atins, toți pașii apar încheiați.
  const finished = status === OrderStatus.PickedUp;
  const current = finished ? STUDENT_TRACK.length : STUDENT_TRACK.indexOf(status);

  return (
    <ol className="track" aria-label={t("track.progressLabel")}>
      {STUDENT_TRACK.map((step, i) => {
        const state = i < current ? "done" : i === current ? "current" : "todo";
        return (
          <li key={step} className={`track__step track__step--${state}`} aria-current={state === "current" ? "step" : undefined}>
            <span className="track__dot" aria-hidden="true">
              {state === "done" ? "✓" : i + 1}
            </span>
            <span className="track__label">{statusLabel(t, step)}</span>
            <span className="visually-hidden">
              {state === "done" ? t("track.done") : state === "current" ? t("track.current") : t("track.todo")}
            </span>
          </li>
        );
      })}
    </ol>
  );
}
