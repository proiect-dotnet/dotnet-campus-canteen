import { api } from "../../api/client";
import { fmt } from "../../components/charts/chartUtils";
import { ErrorState } from "../../components/States";
import { friendlyDay } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";

/**
 * „Porții salvate vs aruncate" pentru ziua aleasă: GET /api/v2/admin/reports/food-saved.
 * Separat de raportul zilnic, care rămâne neschimbat.
 */
export function FoodSavedTile({ date }: { date: string }) {
  const summary = useAsync(() => api.admin.foodSaved(date), [date]);

  return (
    <section className="food-saved" aria-labelledby="food-saved-title">
      {summary.state.kind === "loading" && (
        <p className="hint" role="status">
          Se încarcă porțiile salvate…
        </p>
      )}
      {summary.state.kind === "error" && <ErrorState error={summary.state.error} onRetry={summary.reload} />}
      {summary.state.kind === "ready" &&
        (() => {
          const s = summary.state.data;
          if (s.noShowPortions === 0) {
            return (
              <p id="food-saved-title" className="food-saved__title">
                Nicio porție neridicată {friendlyDay(date)}, deci nimic de salvat.
              </p>
            );
          }
          return (
            <>
              <h2 id="food-saved-title" className="food-saved__title">
                {fmt(s.savedPortions)} din {fmt(s.noShowPortions)} porții neridicate au fost salvate ({s.savedPercent}%)
              </h2>
              <div
                className="meter"
                role="img"
                aria-label={`${s.savedPortions} porții salvate și ${s.wastedPortions} aruncate din ${s.noShowPortions}`}
              >
                <span className="meter__fill" style={{ width: `${s.savedPercent}%` }} />
              </div>
              <p className="food-saved__legend">
                <span>
                  <span className="meter__key meter__key--saved" aria-hidden="true" /> Salvate: <strong className="num">{fmt(s.savedPortions)}</strong>{" "}
                  (ridicate deja: <span className="num">{fmt(s.pickedUpPortions)}</span>)
                </span>
                <span>
                  <span className="meter__key" aria-hidden="true" /> Aruncate: <strong className="num">{fmt(s.wastedPortions)}</strong>
                </span>
              </p>
            </>
          );
        })()}
    </section>
  );
}
