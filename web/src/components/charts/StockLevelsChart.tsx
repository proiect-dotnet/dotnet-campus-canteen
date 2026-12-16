import { AlertTriangle, Check, CircleAlert } from "lucide-react";
import { ingredientLabel } from "../../api/labels";
import type { IngredientRisk, StockLevel } from "../../api/types";
import { fmt } from "./chartUtils";
import "../../styles/live.css";

export const LEVEL_TEXT: Record<StockLevel, string> = { 0: "Ajunge", 1: "Atenție", 2: "Nu ajunge" };

/**
 * Stocul de acum (linia verticală) față de necesarul estimat (bara), pe ingredient.
 * Fiecare rând scrie verdictul în cuvinte, cu icoană diferită, deci nu depinde doar de culoare.
 * Refolosește aspectul graficului „Necesar vs stoc" de pe pagina de prognoză.
 */
export function StockLevelsChart({ rows }: { rows: IngredientRisk[] }) {
  const top = Math.max(1, ...rows.map((r) => Math.max(r.needed, r.inStock)));
  const pct = (v: number) => `${Math.min(100, (v / top) * 100)}%`;

  return (
    <ol className="needs" aria-label="Stoc de acum față de necesarul estimat, pe ingrediente">
      {rows.map((r) => {
        const level = r.level;
        return (
          <li key={r.ingredient} className={`needs__row needs__row--level-${level}`}>
            <span className="needs__label">{ingredientLabel(r.ingredient)}</span>
            <div className="needs__track" aria-hidden="true">
              <span className="needs__bar" style={{ width: pct(r.needed) }} />
              <span className="needs__stock" style={{ left: pct(r.inStock) }} />
            </div>
            <span className="needs__numbers">
              <span className="num">{fmt(r.needed)}</span> necesar · <span className="num">{fmt(r.inStock)}</span> în stoc
            </span>
            <span className={`needs__verdict level-text level-text--${level}`}>
              {level === 2 ? (
                <AlertTriangle size={16} aria-hidden="true" />
              ) : level === 1 ? (
                <CircleAlert size={16} aria-hidden="true" />
              ) : (
                <Check size={16} aria-hidden="true" />
              )}
              {level === 2 ? (
                <>
                  Lipsesc <span className="num">{fmt(r.missing)}</span> buc.
                </>
              ) : (
                LEVEL_TEXT[level]
              )}
            </span>
          </li>
        );
      })}
    </ol>
  );
}
