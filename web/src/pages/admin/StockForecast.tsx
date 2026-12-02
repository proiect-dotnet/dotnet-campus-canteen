import { useState } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { ingredientLabel, ingredientName } from "../../api/labels";
import type { OrderForecastDay, Stock } from "../../api/types";
import { Empty, ErrorState, Loading, Notice } from "../../components/States";
import { shortDay } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";

const HORIZONS = [3, 7, 14];

export function StockForecast() {
  const [days, setDays] = useState(7);

  return (
    <>
      <StockTable />
      <section className="section">
        <div className="section__head">
          <h2 className="h2">Prognoză</h2>
          <div className="field">
            <label htmlFor="horizon">Orizont</label>
            <select id="horizon" value={days} onChange={(e) => setDays(Number(e.target.value))}>
              {HORIZONS.map((d) => (
                <option key={d} value={d}>
                  următoarele {d} zile
                </option>
              ))}
            </select>
          </div>
        </div>
        <p className="hint" style={{ marginBottom: 16, maxWidth: 760 }}>
          Modelul e antrenat pe un istoric sintetic (nu există încă destule comenzi reale), deci cifrele sunt orientative.
        </p>
        <OrdersChart days={days} />
        <StockNeedsTable days={days} />
      </section>
    </>
  );
}

function StockTable() {
  const stocks = useAsync(() => api.admin.stocks(), []);
  const [editing, setEditing] = useState<number | null>(null);
  const [value, setValue] = useState("");
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  async function save(s: Stock) {
    const qty = Number(value);
    if (!Number.isInteger(qty) || qty < 0) {
      setNotice({ tone: "error", text: "Cantitatea trebuie să fie un număr întreg, 0 sau mai mare." });
      return;
    }
    setBusy(true);
    try {
      await api.admin.setStock(ingredientName(s.ingredient), qty);
      setNotice({ tone: "success", text: `Stocul de ${ingredientLabel(s.ingredient).toLowerCase()} este acum ${qty}.` });
      setEditing(null);
      await stocks.refresh();
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="section">
      <div className="section__head">
        <h1 className="h1" style={{ margin: 0 }}>
          Stoc curent
        </h1>
      </div>
      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}
      {stocks.state.kind === "loading" && <Loading label="Se încarcă stocul…" />}
      {stocks.state.kind === "error" && <ErrorState error={stocks.state.error} onRetry={stocks.reload} />}
      {stocks.state.kind === "ready" && stocks.state.data.length === 0 && <Empty title="Nu există încă niciun ingredient în stoc." />}
      {stocks.state.kind === "ready" && stocks.state.data.length > 0 && (
        <div className="table-wrap table-wrap--narrow">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Ingredient</th>
                <th scope="col" className="r">
                  Cantitate
                </th>
                <th scope="col" className="r">
                  <span className="visually-hidden">Acțiune</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {[...stocks.state.data]
                .sort((a, b) => ingredientLabel(a.ingredient).localeCompare(ingredientLabel(b.ingredient), "ro"))
                .map((s) => (
                  <tr key={s.ingredient}>
                    <td>{ingredientLabel(s.ingredient)}</td>
                    {editing === s.ingredient ? (
                      <>
                        <td className="r">
                          <label className="visually-hidden" htmlFor={`qty-${s.ingredient}`}>
                            Cantitate nouă pentru {ingredientLabel(s.ingredient)}
                          </label>
                          <input
                            id={`qty-${s.ingredient}`}
                            type="number"
                            min={0}
                            step={1}
                            value={value}
                            autoFocus
                            onChange={(e) => setValue(e.target.value)}
                            onKeyDown={(e) => {
                              if (e.key === "Enter") void save(s);
                              if (e.key === "Escape") setEditing(null);
                            }}
                          />
                        </td>
                        <td className="r">
                          <span className="row-edit">
                            <button type="button" className="btn btn--primary" onClick={() => save(s)} disabled={busy}>
                              Salvează
                            </button>
                            <button type="button" className="link link--muted" onClick={() => setEditing(null)}>
                              Renunță
                            </button>
                          </span>
                        </td>
                      </>
                    ) : (
                      <>
                        <td className="r">{s.quantity}</td>
                        <td className="r">
                          <button
                            type="button"
                            className="link"
                            onClick={() => {
                              setEditing(s.ingredient);
                              setValue(String(s.quantity));
                              setNotice(null);
                            }}
                          >
                            Modifică<span className="visually-hidden"> {ingredientLabel(s.ingredient)}</span>
                          </button>
                        </td>
                      </>
                    )}
                  </tr>
                ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

/** Un singur grafic: comenzi prezise pe zi, cu intervalul de încredere ca linie verticală. */
function OrdersChart({ days }: { days: number }) {
  const forecast = useAsync(() => api.admin.orderForecast(days), [days]);

  if (forecast.state.kind === "loading") return <Loading label="Se calculează prognoza…" />;
  if (forecast.state.kind === "error") return <ErrorState error={forecast.state.error} onRetry={forecast.reload} />;
  const data = forecast.state.data;
  if (data.length === 0) return <Empty title="Nu există prognoză pentru această perioadă." />;
  return <BarChart data={data} />;
}

function BarChart({ data }: { data: OrderForecastDay[] }) {
  const W = 720;
  const H = 260;
  const pad = { top: 24, right: 8, bottom: 40, left: 40 };
  const max = Math.max(...data.map((d) => d.upperBound), 1);
  const niceMax = Math.ceil(max / 50) * 50;
  const innerW = W - pad.left - pad.right;
  const innerH = H - pad.top - pad.bottom;
  const band = innerW / data.length;
  const barW = Math.min(36, band * 0.55);
  const y = (v: number) => pad.top + innerH - (v / niceMax) * innerH;
  const ticks = [0, niceMax / 2, niceMax];

  return (
    <figure style={{ margin: 0 }}>
      <div className="chart-wrap">
      <svg className="chart" viewBox={`0 0 ${W} ${H}`} role="img" aria-labelledby="chart-title chart-desc">
        <title id="chart-title">Comenzi prezise pe zi</title>
        <desc id="chart-desc">
          {data.map((d) => `${shortDay(d.date)}: ${d.predictedOrders} (între ${d.lowerBound} și ${d.upperBound})`).join("; ")}
        </desc>
        {ticks.map((t) => (
          <g key={t}>
            <line className="grid" x1={pad.left} x2={W - pad.right} y1={y(t)} y2={y(t)} />
            <text x={pad.left - 8} y={y(t) + 4} textAnchor="end">
              {t}
            </text>
          </g>
        ))}
        {data.map((d, i) => {
          const cx = pad.left + band * i + band / 2;
          return (
            <g key={d.date}>
              <rect className="bar" x={cx - barW / 2} y={y(d.predictedOrders)} width={barW} height={y(0) - y(d.predictedOrders)} rx={2} />
              <line className="range" x1={cx} x2={cx} y1={y(d.upperBound)} y2={y(d.lowerBound)} />
              <line className="range" x1={cx - 5} x2={cx + 5} y1={y(d.upperBound)} y2={y(d.upperBound)} />
              <line className="range" x1={cx - 5} x2={cx + 5} y1={y(d.lowerBound)} y2={y(d.lowerBound)} />
              {data.length <= 7 && (
                <text className="value" x={cx} y={y(d.upperBound) - 6} textAnchor="middle">
                  {d.predictedOrders}
                </text>
              )}
              <text x={cx} y={H - pad.bottom + 18} textAnchor="middle">
                {shortDay(d.date).split(",")[0]}
              </text>
              <text x={cx} y={H - pad.bottom + 33} textAnchor="middle">
                {d.date.slice(8)}.{d.date.slice(5, 7)}
              </text>
            </g>
          );
        })}
      </svg>
      </div>
      <figcaption className="legend">
        <span>
          <span className="legend__bar" aria-hidden="true" />
          comenzi prezise
        </span>
        <span>
          <span className="legend__range" aria-hidden="true" />
          interval de încredere 95%
        </span>
      </figcaption>
    </figure>
  );
}

function StockNeedsTable({ days }: { days: number }) {
  const needs = useAsync(() => api.admin.stockNeeds(days), [days]);

  return (
    <>
      <h2 className="h2">Necesar de ingrediente</h2>
      {needs.state.kind === "loading" && <Loading label="Se calculează necesarul…" />}
      {needs.state.kind === "error" && <ErrorState error={needs.state.error} onRetry={needs.reload} />}
      {needs.state.kind === "ready" &&
        (() => {
          const n = needs.state.data;
          const rows = [...n.ingredients].sort((a, b) => b.shortage - a.shortage || a.ingredient.localeCompare(b.ingredient));
          const missing = rows.filter((r) => r.shortage > 0).length;
          return (
            <>
              <p className="figures-note" style={{ marginTop: 0, marginBottom: 12 }}>
                Pentru <span className="num">{n.totalPredictedOrders}</span> comenzi prezise în {n.days} zile, din{" "}
                <span className="num">{n.menuItemCount}</span> feluri.{" "}
                {missing === 0 ? "Stocul acoperă tot." : `${missing} ${missing === 1 ? "ingredient nu ajunge" : "ingrediente nu ajung"}.`}
              </p>
              <div className="table-wrap table-wrap--narrow">
                <table className="table">
                  <thead>
                    <tr>
                      <th scope="col">Ingredient</th>
                      <th scope="col" className="r">
                        Necesar
                      </th>
                      <th scope="col" className="r">
                        În stoc
                      </th>
                      <th scope="col" className="r">
                        Lipsă
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((r) => (
                      <tr key={r.ingredient}>
                        <td>{ingredientLabel(r.ingredient)}</td>
                        <td className="r">{r.needed}</td>
                        <td className="r">{r.inStock}</td>
                        <td className="r">
                          {r.shortage > 0 ? (
                            <span className="shortage" title={`Lipsesc ${r.shortage}`}>
                              ! {r.shortage}
                            </span>
                          ) : (
                            <span className="ok" title="Ajunge">
                              ✓<span className="visually-hidden"> ajunge</span>
                            </span>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </>
          );
        })()}
    </>
  );
}
