import { useState } from "react";
import { api } from "../../api/client";
import { ingredientLabel } from "../../api/labels";
import type { MenuItemForecast } from "../../api/types";
import { BarList } from "../../components/charts/BarList";
import { ChartFrame, ChartSkeleton } from "../../components/charts/ChartFrame";
import { fmt, fmtDayMonth, fmtFullDay, fmtWeekdayLong } from "../../components/charts/chartUtils";
import { ForecastChart } from "../../components/charts/ForecastChart";
import { StockNeedsChart } from "../../components/charts/StockNeedsChart";
import { Empty, ErrorState } from "../../components/States";
import { friendlyDay } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";

const HORIZONS = [7, 14] as const;
const HISTORY_DAYS = 28;
const SYNTHETIC_NOTE =
  "Modelul e antrenat pe un istoric de comenzi generat sintetic (nu pe vânzări reale), deci cifrele sunt orientative.";

/** Prognoza cererii și necesarul de stoc: trei întrebări, trei grafice. */
export function ForecastPage() {
  const [days, setDays] = useState<(typeof HORIZONS)[number]>(7);

  const horizon = (
    <fieldset className="segmented" aria-label="Orizontul prognozei">
      {HORIZONS.map((h) => (
        <label key={h} className="segmented__item">
          <input type="radio" name="horizon" checked={days === h} onChange={() => setDays(h)} />
          {h} zile
        </label>
      ))}
    </fieldset>
  );

  return (
    <section className="stack">
      <div className="toolbar">
        <div>
          <h1 className="h1">Prognoză</h1>
          <p className="refresh-note">Câte comenzi vin, ce se va cere și dacă ajunge stocul. Toate cifrele de aici sunt estimări.</p>
        </div>
        <div className="inline-controls">{horizon}</div>
      </div>

      <DemandSection days={days} />
      <PerItemSection days={days} />
      <StockNeedsSection days={days} />
    </section>
  );
}

function DemandSection({ days }: { days: number }) {
  const data = useAsync(async () => {
    const [history, forecast] = await Promise.all([api.forecast.history(HISTORY_DAYS), api.forecast.orders(days)]);
    return { history, forecast };
  }, [days]);

  if (data.state.kind === "loading") return <ChartSkeleton label="Se încarcă prognoza comenzilor…" height={280} />;
  if (data.state.kind === "error") return <ErrorState error={data.state.error} onRetry={data.reload} />;
  const { history, forecast } = data.state.data;
  if (forecast.length === 0) return <Empty title="Nu există încă date suficiente pentru prognoză." />;

  const first = forecast[0];
  const peak = forecast.reduce((a, b) => (b.predictedOrders > a.predictedOrders ? b : a));
  const low = forecast.reduce((a, b) => (b.predictedOrders < a.predictedOrders ? b : a));
  const title = (
    <>
      Se estimează ~{fmt(first.predictedOrders)} comenzi {friendlyDay(first.date)}
      {peak.date !== first.date && <>, cele mai multe {fmtWeekdayLong(peak.date)}, {fmtDayMonth(peak.date)} (~{fmt(peak.predictedOrders)})</>}
    </>
  );

  return (
    <ChartFrame
      estimate
      title={title}
      how={`linia plină arată comenzile din ultimele ${HISTORY_DAYS} de zile; linia punctată, prognoza; zona colorată e intervalul estimat, în care se așteaptă să cadă numărul real.`}
      note={
        <>
          Cea mai liniștită zi din perioadă: {fmtFullDay(low.date)} (~{fmt(low.predictedOrders)}). {SYNTHETIC_NOTE}
        </>
      }
      table={{
        caption: "Comenzi pe zi: istoric și prognoză",
        columns: ["Zi", "Tip", "Comenzi", "Interval estimat"],
        rows: [
          ...history.map((h) => [fmtFullDay(h.date), "istoric", h.orders, "—"]),
          ...forecast.map((f) => [fmtFullDay(f.date), "prognoză", f.predictedOrders, `${fmt(f.lowerBound)}–${fmt(f.upperBound)}`]),
        ],
      }}
    >
      <ForecastChart
        unit="comenzi"
        yLabel="Comenzi pe zi"
        history={history.map((h) => ({ date: h.date, value: h.orders }))}
        forecast={forecast.map((f) => ({ date: f.date, value: f.predictedOrders, lo: f.lowerBound, hi: f.upperBound }))}
      />
    </ChartFrame>
  );
}

const METHOD_LABEL: Record<MenuItemForecast["method"], string> = {
  ssa: "model ML",
  baseline: "aceeași zi de săptămâna trecută",
};

function PerItemSection({ days }: { days: number }) {
  const data = useAsync(() => api.forecast.menuItems(days), [days]);
  const [dayIndex, setDayIndex] = useState(0);

  if (data.state.kind === "loading") return <ChartSkeleton label="Se încarcă prognoza pe feluri…" />;
  if (data.state.kind === "error") return <ErrorState error={data.state.error} onRetry={data.reload} />;
  const items = data.state.data.filter((i) => i.forecast.length > 0);
  if (items.length === 0) return <Empty title="Nu există feluri în catalog pentru care să se facă prognoza." />;

  const dates = items[0].forecast.map((f) => f.date);
  const idx = Math.min(dayIndex, dates.length - 1);
  const date = dates[idx];
  const rows = items
    .map((i) => ({ item: i, point: i.forecast[idx] }))
    .sort((a, b) => b.point.predictedPortions - a.point.predictedPortions);
  const top = rows[0];
  const baselineCount = items.filter((i) => i.method === "baseline").length;

  return (
    <ChartFrame
      estimate
      title={
        <>
          {top.item.name} se va cere cel mai mult {friendlyDay(date)}: ~{fmt(top.point.predictedPortions)} porții
        </>
      }
      how="fiecare bară e un fel, ordonat de la cel mai cerut; linia subțire peste bară este intervalul estimat."
      controls={
        <div className="field">
          <label htmlFor="item-day">Ziua</label>
          <select id="item-day" value={idx} onChange={(e) => setDayIndex(Number(e.target.value))}>
            {dates.map((d, i) => (
              <option key={d} value={i}>
                {fmtFullDay(d)}
              </option>
            ))}
          </select>
        </div>
      }
      note={
        <>
          Sub fiecare nume apare metoda folosită: „model ML" sau, când modelul nu a fost mai bun la test, regula simplă
          „aceeași zi de săptămâna trecută" ({baselineCount} din {items.length} feluri). {SYNTHETIC_NOTE}
        </>
      }
      table={{
        caption: `Porții estimate pe feluri, ${fmtFullDay(date)}`,
        columns: ["Fel", "Porții estimate", "Interval estimat", "Metodă"],
        rows: rows.map(({ item, point }) => [item.name, point.predictedPortions, `${fmt(point.lowerBound)}–${fmt(point.upperBound)}`, METHOD_LABEL[item.method]]),
      }}
    >
      <BarList
        label={`Porții estimate pe feluri, ${fmtFullDay(date)}`}
        unit="porții"
        approx
        rows={rows.map(({ item, point }) => ({
          key: item.menuItemId,
          label: item.name,
          value: point.predictedPortions,
          lo: point.lowerBound,
          hi: point.upperBound,
          sub: METHOD_LABEL[item.method],
        }))}
      />
    </ChartFrame>
  );
}

function StockNeedsSection({ days }: { days: number }) {
  const data = useAsync(() => api.forecast.stockNeeds(days), [days]);

  if (data.state.kind === "loading") return <ChartSkeleton label="Se calculează necesarul de stoc…" />;
  if (data.state.kind === "error") return <ErrorState error={data.state.error} onRetry={data.reload} />;
  const needs = data.state.data;
  if (needs.ingredients.length === 0) return <Empty title="Niciun fel din catalog nu are ingrediente, deci nu există necesar de calculat." />;

  const short = needs.ingredients.filter((i) => i.shortage > 0);
  const title =
    short.length === 0 ? (
      <>Stocul ajunge pentru următoarele {needs.days} zile</>
    ) : (
      <>
        {short.length === 1 ? "Un ingredient nu ajunge" : `${short.length} ingrediente nu ajung`} pentru următoarele {needs.days} zile
      </>
    );

  return (
    <ChartFrame
      estimate
      title={title}
      how="bara arată cât e nevoie în perioada aleasă; linia verticală închisă arată cât e acum în stoc. Dacă bara trece de linie, stocul nu ajunge."
      note={
        <>
          Calculat din ~{fmt(needs.totalPredictedOrders)} comenzi estimate și rețetele celor {needs.menuItemCount} feluri din catalog.{" "}
          {SYNTHETIC_NOTE}
        </>
      }
      table={{
        caption: `Necesar de ingrediente pentru ${needs.days} zile`,
        columns: ["Ingredient", "Necesar", "În stoc", "Lipsă"],
        rows: needs.ingredients.map((i) => [ingredientLabel(i.ingredient), i.needed, i.inStock, i.shortage]),
      }}
    >
      <StockNeedsChart
        rows={needs.ingredients.map((i) => ({
          key: i.ingredient,
          label: ingredientLabel(i.ingredient),
          needed: i.needed,
          inStock: i.inStock,
          shortage: i.shortage,
        }))}
      />
    </ChartFrame>
  );
}
