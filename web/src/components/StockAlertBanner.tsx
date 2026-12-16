import { AlertTriangle, X } from "lucide-react";
import { useState } from "react";
import { Link } from "react-router-dom";
import { api } from "../api/client";
import { ingredientLabel } from "../api/labels";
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
        {lastChange ? announce(lastChange) : ""}
      </p>
      {visible && (
        <div className={`stock-banner ${critical.length > 0 ? "stock-banner--critical" : "stock-banner--warning"}`}>
          <AlertTriangle size={18} aria-hidden="true" />
          <p className="stock-banner__text">
            <strong>{summary(critical.length, warning.length)}</strong>{" "}
            <span className="stock-banner__names">{[...critical, ...warning].map((a) => ingredientLabel(a.ingredient)).join(", ")}</span>
          </p>
          <Link to="/bucatarie/stoc" className="btn btn--secondary btn--small">
            Vezi stocul
          </Link>
          <button type="button" className="btn btn--quiet btn--small" onClick={() => setDismissed(true)}>
            <X size={16} aria-hidden="true" />
            <span className="visually-hidden">Ascunde alerta</span>
          </button>
        </div>
      )}
    </div>
  );
}

function summary(critical: number, warning: number): string {
  const parts: string[] = [];
  if (critical > 0) parts.push(critical === 1 ? "1 ingredient nu ajunge" : `${critical} ingrediente nu ajung`);
  if (warning > 0) parts.push(warning === 1 ? "1 ingredient e la limită" : `${warning} ingrediente sunt la limită`);
  return `Stoc pentru mâine (estimare): ${parts.join(", ")}.`;
}

function announce(c: StockAlertChange): string {
  const name = ingredientLabel(c.ingredient);
  if (c.resolved) return `Stocul de ${name} ajunge din nou pentru mâine.`;
  if (c.level === 2) return `Atenție: ${name} nu ajunge pentru mâine, lipsesc aproximativ ${c.missing} bucăți.`;
  return `${name} e la limită pentru mâine.`;
}
