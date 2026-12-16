import type { ReactNode } from "react";
import { fmt } from "./chartUtils";

export interface BarRow {
  key: string;
  label: string;
  value: number;
  /** interval estimat (opțional): se desenează ca o „mustață" peste bară */
  lo?: number;
  hi?: number;
  /** text scurt sub etichetă (ex. motivul unei sugestii) */
  sub?: ReactNode;
  /** marcaj discret în dreapta etichetei (ex. „în meniu") */
  badge?: ReactNode;
  /** acțiune discretă pe rând (ex. „Adaugă în meniu") */
  action?: ReactNode;
}

/**
 * Bare orizontale sortate (cea mai mare sus). Valoarea e scrisă direct lângă bară,
 * deci informația nu depinde de culoare și nici de hover.
 */
export function BarList({
  rows,
  unit,
  approx = false,
  max,
  label,
  format = fmt,
}: {
  rows: BarRow[];
  /** „porții" */
  unit: string;
  /** true = valorile sunt estimări (se afișează cu „~") */
  approx?: boolean;
  max?: number;
  /** descrierea listei pentru cititoarele de ecran */
  label: string;
  /** cum se scrie valoarea (implicit număr întreg); ex. o notă cu o zecimală */
  format?: (n: number) => string;
}) {
  const top = max ?? Math.max(1, ...rows.map((r) => r.hi ?? r.value));
  const pct = (v: number) => `${Math.max(0, Math.min(100, (v / top) * 100))}%`;

  return (
    <ol className={`bars ${rows.some((r) => r.action) ? "bars--actions" : ""}`} aria-label={label}>
      {rows.map((r) => {
        const interval = r.lo !== undefined && r.hi !== undefined ? `, interval estimat ${format(r.lo)}–${format(r.hi)}` : "";
        const value = `${approx ? "~" : ""}${format(r.value)}`;
        return (
          <li key={r.key} className="bars__row" title={`${r.label}: ${value} ${unit}${interval}`}>
            <div className="bars__label">
              <span className="bars__name">
                {r.label}
                {r.badge}
              </span>
              {r.sub && <span className="bars__sub">{r.sub}</span>}
            </div>
            <div className="bars__track" aria-hidden="true">
              <span className="bars__bar" style={{ width: pct(r.value) }} />
              {r.lo !== undefined && r.hi !== undefined && (
                <span className="bars__whisker" style={{ left: pct(r.lo), width: `calc(${pct(r.hi)} - ${pct(r.lo)})` }} />
              )}
            </div>
            <div className="bars__value">
              <span className="num">{value}</span> <span className="bars__unit">{unit}</span>
              <span className="visually-hidden">{interval}</span>
            </div>
            {r.action && <div className="bars__action">{r.action}</div>}
          </li>
        );
      })}
    </ol>
  );
}
