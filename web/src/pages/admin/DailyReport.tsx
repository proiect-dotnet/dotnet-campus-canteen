import { useState } from "react";
import { api } from "../../api/client";
import { money } from "../../api/labels";
import { BarList } from "../../components/charts/BarList";
import { ChartFrame, ChartSkeleton } from "../../components/charts/ChartFrame";
import { fmt } from "../../components/charts/chartUtils";
import { Empty, ErrorState } from "../../components/States";
import { RecentFeedbackPanel } from "../../components/RecentFeedbackPanel";
import { friendlyDay, isCompleteDate, today } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";
import { FoodSavedTile } from "./FoodSavedTile";

/** Raportul zilnic: GET /api/v2/admin/reports/daily (doar rolul admin). */
export function DailyReport() {
  const [date, setDate] = useState(today());
  const report = useAsync(() => api.admin.dailyReport(date), [date]);

  return (
    <section>
      <div className="toolbar">
        <div>
          <h1 className="h1">Raportul zilei: {friendlyDay(date)}</h1>
          <p className="refresh-note">Comenzile sunt numărate după ziua ridicării.</p>
        </div>
        <div className="inline-controls">
          <div className="field">
            <label htmlFor="report-date">Ziua</label>
            <input id="report-date" type="date" value={date} onChange={(e) => isCompleteDate(e.target.value) && setDate(e.target.value)} />
          </div>
        </div>
      </div>

      <FoodSavedTile date={date} />

      {report.state.kind === "loading" && <ChartSkeleton label="Se încarcă raportul…" height={160} />}
      {report.state.kind === "error" && <ErrorState error={report.state.error} onRetry={report.reload} />}
      {report.state.kind === "ready" &&
        (() => {
          const r = report.state.data;
          if (r.totalOrders === 0) {
            return (
              <Empty title={`Nicio comandă cu ridicare ${friendlyDay(date)}.`}>
                Alege altă zi din câmpul de sus. Raportul numără doar comenzile reale din baza de date.
              </Empty>
            );
          }
          const inProgress = r.placedOrdersCount + r.cookingOrdersCount + r.almostReadyOrdersCount + r.readyOrdersCount;
          const figures = [
            { label: "Comenzi", value: fmt(r.totalOrders) },
            { label: "Valoare comenzi*", value: money(r.totalRevenue, r.currency) },
            { label: "Ridicate", value: fmt(r.pickedUpOrdersCount) },
            { label: "Neridicate", value: fmt(r.noShowOrdersCount) },
            { label: "Anulate", value: fmt(r.cancelledOrdersCount) },
          ];
          const sold = [...r.itemsSold].sort((a, b) => b.portionsSold - a.portionsSold);
          return (
            <>
              <dl className="figures">
                {figures.map((f) => (
                  <div key={f.label} className="figure">
                    <dt className="figure__label">{f.label}</dt>
                    <dd className="figure__value">{f.value}</dd>
                  </div>
                ))}
              </dl>
              <p className="figures-note">
                * Suma comenzilor neanulate, inclusiv cele neridicate sau încă în lucru (cum o calculează API-ul), nu banii
                încasați efectiv.
                {inProgress > 0 && (
                  <>
                    {" "}
                    Încă în lucru: <span className="num">{r.placedOrdersCount}</span> plasate,{" "}
                    <span className="num">{r.cookingOrdersCount}</span> la gătit,{" "}
                    <span className="num">{r.almostReadyOrdersCount}</span> aproape gata,{" "}
                    <span className="num">{r.readyOrdersCount}</span> gata de ridicat.
                  </>
                )}
              </p>

              {sold.length === 0 ? (
                <Empty title="Nicio porție vândută în această zi." />
              ) : (
                <ChartFrame
                  title={
                    <>
                      {sold[0].name} s-a vândut cel mai mult: {fmt(sold[0].portionsSold)}{" "}
                      {sold[0].portionsSold === 1 ? "porție" : "porții"}
                    </>
                  }
                  how="fiecare bară e un fel; lungimea arată câte porții s-au comandat în ziua aleasă (comenzile anulate nu se numără)."
                  table={{
                    caption: `Porții vândute ${friendlyDay(date)}`,
                    columns: ["Fel", "Porții", "Valoare"],
                    rows: sold.map((s) => [s.name, s.portionsSold, money(s.revenue, r.currency)]),
                  }}
                >
                  <BarList
                    label={`Porții vândute ${friendlyDay(date)}, pe feluri`}
                    unit="porții"
                    rows={sold.map((s) => ({ key: s.menuItemId, label: s.name, value: s.portionsSold, sub: money(s.revenue, r.currency) }))}
                  />
                </ChartFrame>
              )}
            </>
          );
        })()}

      <RecentFeedbackPanel limit={5} />
    </section>
  );
}
