import { formatPenaltyDateTime } from "../../api/errors";
import { Notice } from "../../components/States";
import { usePenalty } from "./StudentArea";

const NOSHOW_THRESHOLD = 3;

export function PenaltyStatusBanner() {
  const { penalty, loading } = usePenalty();

  if (loading || !penalty) return null;

  const { isRestricted, noShowCountLast30Days, restrictedUntil } = penalty;
  const badgeTone = isRestricted ? "problem" : noShowCountLast30Days >= 2 ? "soon" : "neutral";
  const statusHint = isRestricted
    ? "Cont restricționat"
    : noShowCountLast30Days >= 2
      ? "Aproape de limită"
      : "Fără restricții";

  return (
    <div className="penalty-box" aria-live="polite">
      <div className="penalty-strip">
        <span className={`badge badge--${badgeTone}`}>
          <span aria-hidden="true">{isRestricted ? "!" : noShowCountLast30Days >= 2 ? "!" : "•"}</span>
          Abateri NoShow (30 zile): <strong className="num">{noShowCountLast30Days} / {NOSHOW_THRESHOLD}</strong>
        </span>
        <span className="penalty-strip__hint">{statusHint}</span>
      </div>

      {!isRestricted && noShowCountLast30Days === 2 && (
        <Notice tone="warning">
          Atenție: la următoarea comandă neridicată contul va fi restricționat 7 zile.
        </Notice>
      )}

      {isRestricted && (
        <Notice tone="error">
          <strong>Cont restricționat temporar:</strong> ai {noShowCountLast30Days} comenzi neridicate în ultimele 30 de zile.
          {restrictedUntil
            ? ` Nu poți plasa comenzi până la ${formatPenaltyDateTime(restrictedUntil)}.`
            : " Nu poți plasa comenzi deocamdată."}
        </Notice>
      )}
    </div>
  );
}
