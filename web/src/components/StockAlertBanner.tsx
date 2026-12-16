import { AlertTriangle, X } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router-dom";
import { api } from "../api/client";
import { ingredientLabel, type Translate } from "../api/labels";
import type { StockAlertChange } from "../api/types";
import { useAsync } from "../lib/useAsync";
import { STOCK_HUB, useLiveEvent, useLiveRefresh } from "../realtime/realtime";
import "../styles/live.css";

const STOCK_EVENT = "StockAlertChanged";

/**
 * Alertă discretă pentru bucătar și admin, sub meniul de navigare: câte ingrediente nu ajung (sau sunt la limită)
 * pentru mâine. Se actualizează live prin /hubs/stock; dacă conexiunea cade, se reîmprospătează periodic.
 * Ultima schimbare e anunțată politicos cititoarelor de ecran (aria-live="polite").
 */
export function StockAlertBanner() {
  const { t } = useTranslation();
  const data = useAsync(() => api.stock.alerts(), []);
  const [lastChange, setLastChange] = useState<StockAlertChange | null>(null);
  const [dismissed, setDismissed] = useState(false);

  useLiveRefresh(STOCK_HUB, STOCK_EVENT, () => void data.refresh(), 60_000);
  useLiveEvent<StockAlertChange>(STOCK_HUB, STOCK_EVENT, (change) => {
    setLastChange(change);
    // O alertă nouă reapare chiar dacă cea veche a fost ascunsă; o rezolvare nu o readuce.
    if (!change.resolved) setDismissed(false);
  });

  const active = data.state.kind === "ready" ? data.state.data.active : [];
  const critical = active.filter((a) => a.level === 2);
  const warning = active.filter((a) => a.level === 1);
  const visible = !dismissed && active.length > 0;

  return (
    <div className="stock-banner-slot">
      <p className="visually-hidden" aria-live="polite">
        {lastChange ? announce(t, lastChange) : ""}
      </p>
      {visible && (
        <div className={`stock-banner ${critical.length > 0 ? "stock-banner--critical" : "stock-banner--warning"}`}>
          <AlertTriangle size={18} aria-hidden="true" />
          <p className="stock-banner__text">
            <strong>{summary(t, critical.length, warning.length)}</strong>{" "}
            <span className="stock-banner__names">{[...critical, ...warning].map((a) => ingredientLabel(a.ingredient, t)).join(", ")}</span>
          </p>
          <Link to="/bucatarie/stoc" className="btn btn--secondary btn--small">
            {t("stockBanner.viewStock")}
          </Link>
          <button type="button" className="btn btn--quiet btn--small" onClick={() => setDismissed(true)}>
            <X size={16} aria-hidden="true" />
            <span className="visually-hidden">{t("stockBanner.dismiss")}</span>
          </button>
        </div>
      )}
    </div>
  );
}

function summary(t: Translate, critical: number, warning: number): string {
  const parts: string[] = [];
  if (critical > 0) parts.push(String(critical === 1 ? t("stockBanner.oneShort") : t("stockBanner.manyShort", { count: critical })));
  if (warning > 0) parts.push(String(warning === 1 ? t("stockBanner.oneLow") : t("stockBanner.manyLow", { count: warning })));
  return String(t("stockBanner.summary", { parts: parts.join(", ") }));
}

function announce(t: Translate, c: StockAlertChange): string {
  const name = ingredientLabel(c.ingredient, t);
  if (c.resolved) return String(t("stockBanner.announceResolved", { name }));
  if (c.level === 2) return String(t("stockBanner.announceCritical", { name, missing: c.missing }));
  return String(t("stockBanner.announceWarning", { name }));
}
