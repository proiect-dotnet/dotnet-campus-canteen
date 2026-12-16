import { useTranslation } from "react-i18next";
import { formatPenaltyDateTime } from "../../api/errors";
import { Notice } from "../../components/States";
import { usePenalty } from "./StudentArea";

const NOSHOW_THRESHOLD = 3;

export function PenaltyStatusBanner() {
  const { t } = useTranslation();
  const { penalty, loading } = usePenalty();

  if (loading || !penalty) return null;

  const { isRestricted, noShowCountLast30Days, restrictedUntil } = penalty;
  const badgeTone = isRestricted ? "problem" : noShowCountLast30Days >= 2 ? "soon" : "neutral";
  const statusHint = isRestricted
    ? t("penalty.restricted")
    : noShowCountLast30Days >= 2
      ? t("penalty.nearLimit")
      : t("penalty.noRestrictions");

  return (
    <div className="penalty-box" aria-live="polite">
      <div className="penalty-strip">
        <span className={`badge badge--${badgeTone}`}>
          <span aria-hidden="true">{isRestricted ? "!" : noShowCountLast30Days >= 2 ? "!" : "•"}</span>
          {t("penalty.counter")}
          <strong className="num">{noShowCountLast30Days} / {NOSHOW_THRESHOLD}</strong>
        </span>
        <span className="penalty-strip__hint">{statusHint}</span>
      </div>

      {!isRestricted && noShowCountLast30Days === 2 && <Notice tone="warning">{t("penalty.warningNextNoShow")}</Notice>}

      {isRestricted && (
        <Notice tone="error">
          <strong>{t("penalty.restrictedTitle")}</strong>
          {t("penalty.restrictedBody", { count: noShowCountLast30Days })}
          {restrictedUntil
            ? t("penalty.restrictedUntil", { date: formatPenaltyDateTime(restrictedUntil) })
            : t("penalty.restrictedNoDate")}
        </Notice>
      )}
    </div>
  );
}
