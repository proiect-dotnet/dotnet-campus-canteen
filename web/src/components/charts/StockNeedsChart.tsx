import { AlertTriangle, Check } from "lucide-react";
import { fmt } from "./chartUtils";

export interface StockNeedRow {
  key: string;
  label: string;
  needed: number;
  inStock: number;
  shortage: number;
}

/**
 * Necesar estimat (bara) față de stocul curent (linia verticală). Fiecare rând spune în cuvinte
 * „Ajunge" sau „Lipsesc N", cu icoană, deci verdictul nu depinde de culoare.
 * Rândurile care nu ajung sunt primele.
 */
export function StockNeedsChart({ rows, unit = "buc." }: { rows: StockNeedRow[]; unit?: string }) {
  const sorted = [...rows].sort((a, b) => b.shortage - a.shortage || b.needed / Math.max(1, b.inStock) - a.needed / Math.max(1, a.inStock));
  const top = Math.max(1, ...rows.map((r) => Math.max(r.needed, r.inStock)));
  const pct = (v: number) => `${Math.min(100, (v / top) * 100)}%`;

  return (
    <ol className="needs" aria-label="Necesar estimat față de stoc, pe ingrediente">
      {sorted.map((r) => {
        const short = r.shortage > 0;
        return (
          <li key={r.key} className={`needs__row ${short ? "needs__row--short" : ""}`}>
            <span className="needs__label">{r.label}</span>
            <div className="needs__track" aria-hidden="true">
              <span className="needs__bar" style={{ width: pct(r.needed) }} />
              <span className="needs__stock" style={{ left: pct(r.inStock) }} />
            </div>
            <span className="needs__numbers">
              <span className="num">{fmt(r.needed)}</span> necesar · <span className="num">{fmt(r.inStock)}</span> în stoc
            </span>
            <span className={`needs__verdict ${short ? "needs__verdict--short" : "needs__verdict--ok"}`}>
              {short ? <AlertTriangle size={16} aria-hidden="true" /> : <Check size={16} aria-hidden="true" />}
              {short ? (
                <>
                  Lipsesc <span className="num">{fmt(r.shortage)}</span> {unit}
                </>
              ) : (
                "Ajunge"
              )}
            </span>
          </li>
        );
      })}
    </ol>
  );
}
