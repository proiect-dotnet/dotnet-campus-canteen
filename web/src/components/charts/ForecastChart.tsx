import { useId, useState, type KeyboardEvent, type PointerEvent } from "react";
import { fmt, fmtDayMonth, fmtFullDay, niceTicks, useElementWidth } from "./chartUtils";

export interface HistoryPoint {
  date: string;
  value: number;
}
export interface ForecastPoint {
  date: string;
  value: number;
  lo: number;
  hi: number;
}

type Point = { date: string; value: number; kind: "history" | "forecast"; lo?: number; hi?: number };

/**
 * Linie în timp: istoricul plin, prognoza întreruptă (linie punctată) cu banda „interval estimat".
 * Istoricul și prognoza se deosebesc prin stil (plin / punctat), culoare și etichete directe,
 * nu doar prin culoare. Tooltip la mouse/atingere; din tastatură: săgeți stânga/dreapta.
 */
export function ForecastChart({
  history,
  forecast,
  unit,
  yLabel,
}: {
  history: HistoryPoint[];
  forecast: ForecastPoint[];
  /** la plural, pentru tooltip: „comenzi" */
  unit: string;
  /** eticheta axei Y: „Comenzi pe zi" */
  yLabel: string;
}) {
  const [wrapRef, width] = useElementWidth<HTMLDivElement>();
  const [active, setActive] = useState<number | null>(null);
  const descId = useId();

  const points: Point[] = [
    ...history.map((h) => ({ date: h.date, value: h.value, kind: "history" as const })),
    ...forecast.map((f) => ({ date: f.date, value: f.value, kind: "forecast" as const, lo: f.lo, hi: f.hi })),
  ];
  if (points.length < 2) return null;

  const narrow = width < 560;
  const height = narrow ? 240 : 300;
  const m = { top: 20, right: narrow ? 70 : 84, bottom: 34, left: 44 };
  const innerW = width - m.left - m.right;
  const innerH = height - m.top - m.bottom;

  const maxY = Math.max(...points.map((p) => p.hi ?? p.value));
  const ticks = niceTicks(maxY, narrow ? 3 : 4);
  const top = ticks[ticks.length - 1];
  const x = (i: number) => m.left + (i * innerW) / (points.length - 1);
  const y = (v: number) => m.top + innerH - (v / top) * innerH;

  const lastHist = history.length - 1;
  const histPath = history.map((h, i) => `${i === 0 ? "M" : "L"}${x(i)},${y(h.value)}`).join(" ");
  // Prognoza pornește din ultimul punct de istoric, ca linia să nu aibă o gaură.
  const fcStart = lastHist >= 0 ? `M${x(lastHist)},${y(history[lastHist].value)}` : "";
  const fcPath =
    fcStart + forecast.map((f, i) => `${fcStart || i > 0 ? "L" : "M"}${x(history.length + i)},${y(f.value)}`).join(" ");
  const band =
    forecast.length > 0
      ? [
          ...forecast.map((f, i) => `${i === 0 ? "M" : "L"}${x(history.length + i)},${y(f.hi)}`),
          ...[...forecast].reverse().map((f, i) => `L${x(history.length + forecast.length - 1 - i)},${y(f.lo)}`),
          "Z",
        ].join(" ")
      : "";

  // Etichete pe axa X la cel puțin ~70 px distanță, ca să nu se suprapună.
  const every = Math.max(1, Math.ceil(70 / (innerW / (points.length - 1))));
  const xLabels = points.map((p, i) => ({ i, p })).filter(({ i }) => (points.length - 1 - i) % every === 0);

  const pick = (clientX: number, rect: DOMRect) => {
    const rel = clientX - rect.left - m.left;
    const i = Math.round((rel / innerW) * (points.length - 1));
    setActive(Math.max(0, Math.min(points.length - 1, i)));
  };

  const onKey = (e: KeyboardEvent) => {
    const current = active ?? lastHist;
    const next =
      e.key === "ArrowLeft" ? current - 1 : e.key === "ArrowRight" ? current + 1 : e.key === "Home" ? 0 : e.key === "End" ? points.length - 1 : null;
    if (next === null) return;
    e.preventDefault();
    setActive(Math.max(0, Math.min(points.length - 1, next)));
  };

  const a = active !== null ? points[active] : null;
  const describe = (p: Point) =>
    p.kind === "history"
      ? `${fmtFullDay(p.date)}: ${fmt(p.value)} ${unit} (istoric)`
      : `${fmtFullDay(p.date)}: aproximativ ${fmt(p.value)} ${unit}, interval estimat ${fmt(p.lo!)}–${fmt(p.hi!)}`;

  const lastFc = forecast.length - 1;
  const tooltipLeft = a ? Math.min(Math.max(x(active!) - 90, 0), width - 180) : 0;

  return (
    <div className="fchart" ref={wrapRef}>
      <div
        className="fchart__plot"
        tabIndex={0}
        role="group"
        aria-label={`Grafic: ${yLabel}. Folosește săgețile stânga și dreapta ca să citești fiecare zi.`}
        aria-describedby={descId}
        onKeyDown={onKey}
        onFocus={() => active === null && setActive(lastHist >= 0 ? lastHist : 0)}
        onBlur={() => setActive(null)}
        onPointerMove={(e: PointerEvent<HTMLDivElement>) => pick(e.clientX, e.currentTarget.getBoundingClientRect())}
        onPointerDown={(e: PointerEvent<HTMLDivElement>) => pick(e.clientX, e.currentTarget.getBoundingClientRect())}
        onPointerLeave={() => setActive(null)}
      >
        <svg width={width} height={height} aria-hidden="true" className="fchart__svg">
          {/* axa Y: puține repere, linii foarte discrete */}
          {ticks.map((t) => (
            <g key={t}>
              <line x1={m.left} x2={width - m.right} y1={y(t)} y2={y(t)} className="fchart__grid" />
              <text x={m.left - 8} y={y(t)} className="fchart__tick" textAnchor="end" dominantBaseline="middle">
                {fmt(t)}
              </text>
            </g>
          ))}
          <text x={0} y={10} className="fchart__axis-label">
            {yLabel}
          </text>

          {/* granița azi / prognoză */}
          {lastHist >= 0 && forecast.length > 0 && (
            <g>
              <line x1={x(lastHist)} x2={x(lastHist)} y1={m.top} y2={m.top + innerH} className="fchart__divider" />
              <text x={x(lastHist) + 6} y={m.top + 12} className="fchart__divider-label">
                prognoză →
              </text>
            </g>
          )}

          {band && <path d={band} className="fchart__band" />}
          {history.length > 1 && <path d={histPath} className="fchart__history" />}
          {forecast.length > 0 && <path d={fcPath} className="fchart__forecast" />}

          {/* etichete directe pe serii, în loc de legendă */}
          {lastHist >= 0 && (
            <text x={x(0) + 4} y={y(history[0].value) - 12} textAnchor="start" className="fchart__series-label fchart__series-label--history">
              istoric
            </text>
          )}
          {lastFc >= 0 && (
            <text x={x(points.length - 1) + 8} y={y(forecast[lastFc].value)} dominantBaseline="middle" className="fchart__series-label fchart__series-label--forecast">
              ~{fmt(forecast[lastFc].value)}
            </text>
          )}

          {/* axa X */}
          <line x1={m.left} x2={width - m.right} y1={m.top + innerH} y2={m.top + innerH} className="fchart__axis" />
          {xLabels.map(({ i, p }) => (
            <text key={p.date} x={x(i)} y={height - 10} textAnchor="middle" className="fchart__tick">
              {fmtDayMonth(p.date)}
            </text>
          ))}

          {/* punctul activ */}
          {a && (
            <g>
              <line x1={x(active!)} x2={x(active!)} y1={m.top} y2={m.top + innerH} className="fchart__cursor" />
              <circle cx={x(active!)} cy={y(a.value)} r={5} className={a.kind === "history" ? "fchart__dot" : "fchart__dot fchart__dot--forecast"} />
            </g>
          )}
        </svg>

        {a && (
          <div className="fchart__tooltip" style={{ left: tooltipLeft }} aria-hidden="true">
            <span className="fchart__tooltip-day">{fmtFullDay(a.date)}</span>
            {a.kind === "history" ? (
              <span>
                <strong className="num">{fmt(a.value)}</strong> {unit} <span className="muted">(istoric)</span>
              </span>
            ) : (
              <>
                <span>
                  ~<strong className="num">{fmt(a.value)}</strong> {unit} <span className="muted">(prognoză)</span>
                </span>
                <span className="muted">
                  interval estimat <span className="num">{fmt(a.lo!)}–{fmt(a.hi!)}</span>
                </span>
              </>
            )}
          </div>
        )}
      </div>

      <p className="fchart__key" id={descId}>
        <span className="key key--history">istoric</span>
        <span className="key key--forecast">prognoză</span>
        <span className="key key--band">interval estimat</span>
      </p>
      <p className="visually-hidden" aria-live="polite">
        {a ? describe(a) : ""}
      </p>
    </div>
  );
}
