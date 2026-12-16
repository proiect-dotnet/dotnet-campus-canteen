import { Link } from "react-router-dom";
import { api } from "../../api/client";
import { ingredientLabel } from "../../api/labels";
import type { StockAlerts } from "../../api/types";
import { ChartFrame, ChartSkeleton } from "../../components/charts/ChartFrame";
import { fmt, fmtFullDay } from "../../components/charts/chartUtils";
import { LEVEL_TEXT, StockLevelsChart } from "../../components/charts/StockLevelsChart";
import { ErrorState } from "../../components/States";
import { formatTime } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";
import { LiveIndicator } from "../../realtime/LiveIndicator";
import { STOCK_HUB, useLiveRefresh } from "../../realtime/realtime";

/** „Stoc live": stocul de acum față de necesarul estimat pentru mâine, actualizat prin SignalR. */
export function StockLivePage() {
  const data = useAsync(() => api.stock.alerts(), []);
  const status = useLiveRefresh(STOCK_HUB, "StockAlertChanged", () => void data.refresh(), 15_000);

  return (
    <section className="stack">
      <div className="toolbar">
        <div>
          <h1 className="h1">Stoc live</h1>
          <p className="refresh-note">Stocul de acum, comparat cu ce se estimează că se va mai comanda pentru mâine.</p>
        </div>
        <div className="inline-controls live-actions">
          <LiveIndicator status={status} />
          <Link to="/bucatarie/cumparaturi" className="btn btn--secondary">
            Listă de cumpărături
          </Link>
        </div>
      </div>

      {data.state.kind === "loading" && <ChartSkeleton label="Se încarcă stocul…" height={320} />}
      {data.state.kind === "error" && <ErrorState error={data.state.error} onRetry={data.reload} />}
      {data.state.kind === "ready" && <StockLevels alerts={data.state.data} />}
    </section>
  );
}

function StockLevels({ alerts }: { alerts: StockAlerts }) {
  const needed = alerts.items.filter((i) => i.needed > 0 || i.level !== 0);
  const critical = needed.filter((i) => i.level === 2).length;
  const warning = needed.filter((i) => i.level === 1).length;

  const title =
    needed.length === 0
      ? "Pentru mâine nu se estimează nicio comandă în plus"
      : critical > 0
        ? `${critical === 1 ? "Un ingredient nu ajunge" : `${critical} ingrediente nu ajung`} pentru mâine`
        : warning > 0
          ? `Stocul ajunge pentru mâine, dar ${warning === 1 ? "un ingredient e" : `${warning} ingrediente sunt`} la limită`
          : "Stocul ajunge pentru tot ce se estimează mâine";

  return (
    <ChartFrame
      estimate
      title={title}
      how={`bara este necesarul estimat pentru ${fmtFullDay(alerts.date)}, linia verticală e stocul de acum. „Atenție" înseamnă că rămân mai puțin de ${alerts.warningMarginPercent}% în plus.`}
      note={
        <>
          Necesarul = prognoza pe feluri pentru mâine ({alerts.usesPublishedMenu ? "doar felurile din meniul publicat" : "toate felurile, meniul de mâine nu e publicat încă"}),
          minus cele {fmt(alerts.orderedPortions)} porții deja comandate (ele au scăzut deja stocul). Prognoza e antrenată pe istoric sintetic, deci cifrele sunt orientative.
          Nu afișăm o oră a epuizării: aplicația nu are date despre consumul pe ore. Verificat la {formatTime(alerts.evaluatedAt)}.
        </>
      }
      table={{
        caption: "Stoc față de necesar, pe ingrediente",
        columns: ["Ingredient", "Necesar estimat", "În stoc", "Lipsă", "Verdict"],
        rows: needed.map((i) => [ingredientLabel(i.ingredient), i.needed, i.inStock, i.missing, LEVEL_TEXT[i.level]]),
      }}
    >
      {needed.length === 0 ? (
        <p className="state__body">Niciun ingredient nu e necesar după comenzile deja plasate.</p>
      ) : (
        <StockLevelsChart rows={needed} />
      )}
    </ChartFrame>
  );
}
