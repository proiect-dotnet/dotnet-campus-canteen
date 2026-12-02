import { useState, type FormEvent } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { ingredientLabel, ingredientName } from "../../api/labels";
import type { Stock } from "../../api/types";
import { fmt } from "../../components/charts/chartUtils";
import { Empty, ErrorState, ListSkeleton, Notice } from "../../components/States";
import { useAsync } from "../../lib/useAsync";

/** Stocul curent pe ingrediente (GET/PUT /api/v2/kitchen/stocks), cu o singură modificare odată. */
export function StockPage() {
  const stocks = useAsync(() => api.admin.stocks(), []);
  const [editing, setEditing] = useState<number | null>(null);
  const [value, setValue] = useState("");
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  const parsed = Number(value);
  const valueError = value.trim() === "" ? "Scrie cantitatea." : !Number.isInteger(parsed) || parsed < 0 ? "Folosește un număr întreg, 0 sau mai mare." : null;

  async function save(e: FormEvent, s: Stock) {
    e.preventDefault();
    if (valueError) return;
    setBusy(true);
    setNotice(null);
    try {
      await api.admin.setStock(ingredientName(s.ingredient), parsed);
      setNotice({ tone: "success", text: `Stocul de ${ingredientLabel(s.ingredient).toLowerCase()} este acum ${fmt(parsed)}.` });
      setEditing(null);
      await stocks.refresh();
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err) });
    } finally {
      setBusy(false);
    }
  }

  const sorted = stocks.state.kind === "ready" ? [...stocks.state.data].sort((a, b) => ingredientLabel(a.ingredient).localeCompare(ingredientLabel(b.ingredient), "ro")) : [];

  return (
    <section className="narrow-wide">
      <div className="toolbar">
        <div>
          <h1 className="h1">Stoc</h1>
          <p className="refresh-note">Cantitățile se scad automat la plasarea comenzilor. Aici le corectezi după inventar sau aprovizionare.</p>
        </div>
      </div>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      {stocks.state.kind === "loading" && <ListSkeleton rows={6} label="Se încarcă stocul…" />}
      {stocks.state.kind === "error" && <ErrorState error={stocks.state.error} onRetry={stocks.reload} />}
      {stocks.state.kind === "ready" && sorted.length === 0 && <Empty title="Nu există încă ingrediente în stoc." />}
      {sorted.length > 0 && (
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">Stocul curent pe ingrediente</caption>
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
              {sorted.map((s) => (
                <tr key={s.ingredient}>
                  <th scope="row">{ingredientLabel(s.ingredient)}</th>
                  <td className="r num">{fmt(s.quantity)}</td>
                  <td className="r">
                    {editing === s.ingredient ? (
                      <form className="row-edit" onSubmit={(e) => save(e, s)} noValidate>
                        <label className="visually-hidden" htmlFor={`qty-${s.ingredient}`}>
                          Cantitate nouă pentru {ingredientLabel(s.ingredient)}
                        </label>
                        <input
                          id={`qty-${s.ingredient}`}
                          type="number"
                          min={0}
                          step={1}
                          inputMode="numeric"
                          value={value}
                          autoFocus
                          aria-invalid={!!valueError}
                          aria-describedby={`qty-msg-${s.ingredient}`}
                          onChange={(e) => setValue(e.target.value)}
                        />
                        <button className="btn btn--primary btn--small" disabled={busy || !!valueError}>
                          Salvează
                        </button>
                        <button type="button" className="link" onClick={() => setEditing(null)}>
                          Renunță
                        </button>
                        {valueError && (
                          <span id={`qty-msg-${s.ingredient}`} className="field__error">
                            {valueError}
                          </span>
                        )}
                      </form>
                    ) : (
                      <button
                        type="button"
                        className="link"
                        onClick={() => {
                          setEditing(s.ingredient);
                          setValue(String(s.quantity));
                        }}
                      >
                        Modifică <span className="visually-hidden">{ingredientLabel(s.ingredient)}</span>
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
