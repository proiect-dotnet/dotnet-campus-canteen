import { Download } from "lucide-react";
import { useState } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { ingredientLabel } from "../../api/labels";
import { fmt, fmtFullDay } from "../../components/charts/chartUtils";
import { Empty, ErrorState, Loading, Notice } from "../../components/States";
import { addDays, isoDate, tomorrow } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";

const MARGINS = [0, 10, 20, 30] as const;
const lei = (v: number) => new Intl.NumberFormat("ro-RO", { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(v);

/** Zilele acceptate de backend: de mâine până la 14 zile înainte. */
const DAY_OPTIONS = Array.from({ length: 14 }, (_, i) => isoDate(addDays(new Date(), i + 1)));

/** Lista de cumpărături: necesarul estimat pentru o zi, plus o marjă, minus stocul de acum. */
export function ShoppingListPage() {
  const [date, setDate] = useState(tomorrow());
  const [margin, setMargin] = useState<number>(10);
  const [downloading, setDownloading] = useState(false);
  const [downloadError, setDownloadError] = useState<unknown>(null);
  const data = useAsync(() => api.stock.shoppingList(date, margin), [date, margin]);

  async function downloadCsv() {
    setDownloading(true);
    setDownloadError(null);
    try {
      const blob = await api.stock.shoppingListCsv(date, margin);
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `lista-cumparaturi-${date}.csv`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    } catch (error) {
      setDownloadError(error);
    } finally {
      setDownloading(false);
    }
  }

  const list = data.state.kind === "ready" ? data.state.data : null;
  const toBuy = list?.items.filter((i) => i.toBuy > 0) ?? [];

  return (
    <section className="stack">
      <div className="toolbar">
        <div>
          <h1 className="h1">Listă de cumpărături</h1>
          <p className="refresh-note">Ce trebuie cumpărat ca să ajungă stocul pentru ziua aleasă. Cantitățile sunt estimări.</p>
        </div>
        <div className="inline-controls">
          <div className="field">
            <label htmlFor="shop-day">Ziua</label>
            <select id="shop-day" value={date} onChange={(e) => setDate(e.target.value)}>
              {DAY_OPTIONS.map((d) => (
                <option key={d} value={d}>
                  {fmtFullDay(d)}
                </option>
              ))}
            </select>
          </div>
          <fieldset className="segmented" aria-label="Marja de siguranță">
            {MARGINS.map((m) => (
              <label key={m} className="segmented__item">
                <input type="radio" name="margin" checked={margin === m} onChange={() => setMargin(m)} />+{m}%
              </label>
            ))}
          </fieldset>
          <button type="button" className="btn btn--primary" onClick={downloadCsv} disabled={downloading || list === null}>
            <Download size={16} aria-hidden="true" />
            {downloading ? "Se descarcă…" : "Descarcă CSV"}
          </button>
        </div>
      </div>

      {downloadError !== null && (
        <Notice tone="error" onClose={() => setDownloadError(null)}>
          Nu am putut descărca fișierul: {errorMessage(downloadError)}
        </Notice>
      )}

      {data.state.kind === "loading" && <Loading label="Se calculează lista…" />}
      {data.state.kind === "error" && <ErrorState error={data.state.error} onRetry={data.reload} />}
      {list && (
        <>
          <p className="lede">
            {toBuy.length === 0 ? (
              <>Stocul de acum ajunge pentru {fmtFullDay(list.date)}, chiar și cu marja de {list.marginPercent}%.</>
            ) : (
              <>
                Pentru {fmtFullDay(list.date)} trebuie cumpărate <strong className="num">{toBuy.length}</strong>{" "}
                {toBuy.length === 1 ? "ingredient" : "ingrediente"}, cost estimat <strong className="num">{lei(list.totalEstimatedCost)}</strong>.
              </>
            )}
          </p>
          {list.items.length === 0 ? (
            <Empty title="Nu se estimează niciun necesar pentru ziua aleasă." />
          ) : (
            <div className="table-wrap">
              <table className="table">
                <caption className="visually-hidden">Lista de cumpărături pentru {fmtFullDay(list.date)}</caption>
                <thead>
                  <tr>
                    <th scope="col">Ingredient</th>
                    <th scope="col" className="r">
                      Necesar estimat
                    </th>
                    <th scope="col" className="r">
                      Cu marjă +{list.marginPercent}%
                    </th>
                    <th scope="col" className="r">
                      În stoc
                    </th>
                    <th scope="col" className="r">
                      De cumpărat
                    </th>
                    <th scope="col" className="r">
                      Cost estimat
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {list.items.map((i) => (
                    <tr key={i.ingredient} className={i.toBuy > 0 ? "row--buy" : undefined}>
                      <th scope="row">{ingredientLabel(i.ingredient)}</th>
                      <td className="r num">{fmt(i.needed)}</td>
                      <td className="r num">{fmt(i.neededWithMargin)}</td>
                      <td className="r num">{fmt(i.inStock)}</td>
                      <td className="r num">{i.toBuy > 0 ? <strong>{fmt(i.toBuy)}</strong> : "nimic"}</td>
                      <td className="r num">{i.toBuy > 0 ? lei(i.estimatedCost) : "—"}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <p className="chart-card__note">
            Necesarul vine din prognoza pe feluri ({list.usesPublishedMenu ? "felurile din meniul publicat" : "toate felurile, meniul zilei nu e publicat încă"}), minus cele{" "}
            {fmt(list.orderedPortions)} porții deja comandate, care au scăzut deja stocul. Costul folosește prețul unitar din stoc. Prognoza e antrenată pe date
            sintetice, deci cantitățile sunt orientative.
          </p>
        </>
      )}
    </section>
  );
}
