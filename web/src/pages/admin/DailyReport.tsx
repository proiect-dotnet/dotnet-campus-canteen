import { useState } from "react";
import { api } from "../../api/client";
import { money } from "../../api/labels";
import { Empty, ErrorState, Loading } from "../../components/States";
import { friendlyDay, isCompleteDate, today } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";

export function DailyReport() {
  const [date, setDate] = useState(today());
  const report = useAsync(() => api.admin.dailyReport(date), [date]);

  return (
    <section>
      <div className="toolbar">
        <h1 className="h1">Raportul zilei: {friendlyDay(date)}</h1>
        <div className="inline-controls">
          <div className="field">
            <label htmlFor="report-date">Ziua</label>
            <input id="report-date" type="date" value={date} onChange={(e) => isCompleteDate(e.target.value) && setDate(e.target.value)} />
          </div>
        </div>
      </div>

      {report.state.kind === "loading" && <Loading label="Se încarcă raportul…" />}
      {report.state.kind === "error" && <ErrorState error={report.state.error} onRetry={report.reload} />}
      {report.state.kind === "ready" &&
        (() => {
          const r = report.state.data;
          if (r.totalOrders === 0) {
            return (
              <Empty title={`Nicio comandă cu ridicare ${friendlyDay(date)}.`}>
                Raportul numără comenzile după ziua ridicării. Alege altă zi din câmpul de sus.
              </Empty>
            );
          }
          const inProgress = r.placedOrdersCount + r.cookingOrdersCount + r.almostReadyOrdersCount + r.readyOrdersCount;
          const figures = [
            { label: "Comenzi", value: String(r.totalOrders) },
            { label: "Valoare comenzi*", value: money(r.totalRevenue, r.currency) },
            { label: "Ridicate", value: String(r.pickedUpOrdersCount) },
            { label: "Neridicate", value: String(r.noShowOrdersCount) },
            { label: "Anulate", value: String(r.cancelledOrdersCount) },
          ];
          const sold = [...r.itemsSold].sort((a, b) => b.portionsSold - a.portionsSold);
          return (
            <>
              <dl className="figures">
                {figures.map((f) => (
                  <div key={f.label} className="figure">
                    <dt className="figure__label">{f.label}</dt>
                    <dd className="figure__value" style={{ margin: 0 }}>
                      {f.value}
                    </dd>
                  </div>
                ))}
              </dl>
              <p className="figures-note">
                * Suma tuturor comenzilor neanulate, inclusiv cele neridicate sau încă în lucru (cum o calculează
                API-ul), nu banii încasați efectiv.
              </p>
              {inProgress > 0 && (
                <p className="figures-note">
                  Încă în lucru: <span className="num">{r.placedOrdersCount}</span> plasate,{" "}
                  <span className="num">{r.cookingOrdersCount}</span> la gătit,{" "}
                  <span className="num">{r.almostReadyOrdersCount}</span> aproape gata,{" "}
                  <span className="num">{r.readyOrdersCount}</span> gata de ridicat.
                </p>
              )}

              <h2 className="h2">Ce s-a vândut</h2>
              {sold.length === 0 ? (
                <Empty title="Nicio porție vândută în această zi." />
              ) : (
                <div className="table-wrap table-wrap--narrow">
                  <table className="table">
                    <thead>
                      <tr>
                        <th scope="col">Fel</th>
                        <th scope="col" className="r">
                          Porții
                        </th>
                        <th scope="col" className="r">
                          Valoare
                        </th>
                      </tr>
                    </thead>
                    <tbody>
                      {sold.map((s) => (
                        <tr key={s.menuItemId}>
                          <td className="wrap">{s.name}</td>
                          <td className="r">{s.portionsSold}</td>
                          <td className="r">{money(s.revenue, r.currency)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </>
          );
        })()}
    </section>
  );
}
