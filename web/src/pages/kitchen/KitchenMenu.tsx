import { useState } from "react";
import { api } from "../../api/client";
import { errorMessage, isNotFound } from "../../api/errors";
import { money, suggestionReason } from "../../api/labels";
import type { DailyMenu, MenuItem } from "../../api/types";
import { BarList } from "../../components/charts/BarList";
import { fmt } from "../../components/charts/chartUtils";
import { Empty, ErrorState, ListSkeleton, Loading, Notice } from "../../components/States";
import { addDays, friendlyDay, isCompleteDate, isoDate, today, tomorrow } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";

const MIN_SIZE = 1;
const MAX_SIZE = 20;

/**
 * Două lucruri diferite, ținute separat:
 *  - sugestia (GET …/suggestion) e doar o propunere, nu se salvează nimic;
 *  - meniul creat (POST /kitchen/dailymenus + …/menuitems) e ce văd studenții.
 */
export function KitchenMenu() {
  const [date, setDate] = useState(tomorrow());
  const [size, setSize] = useState(5);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [toAdd, setToAdd] = useState("");

  // Sugestia e permisă doar de mâine până la +14 zile (DailyMenuSuggestionLimits).
  const suggestionAllowed = date >= tomorrow() && date <= isoDate(addDays(new Date(), 14));

  const catalog = useAsync(() => api.kitchen.menuItems(), []);
  const menu = useAsync(
    () =>
      api.kitchen.dailyMenuByDate(date).catch((e) => {
        if (isNotFound(e)) return null;
        throw e;
      }),
    [date],
  );
  const suggestion = useAsync(
    async () => (suggestionAllowed ? api.kitchen.suggestion(date, size) : null),
    [date, size, suggestionAllowed],
  );

  const items: MenuItem[] = catalog.state.kind === "ready" ? catalog.state.data : [];
  const byId = new Map(items.map((i) => [i.id, i]));
  const current: DailyMenu | null = menu.state.kind === "ready" ? menu.state.data : null;
  const inMenu = new Set(current?.menuItemIds ?? []);

  async function run(key: string, action: () => Promise<unknown>, success: string) {
    setBusy(key);
    setNotice(null);
    try {
      await action();
      setNotice({ tone: "success", text: success });
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err) });
    } finally {
      await menu.refresh();
      setBusy(null);
    }
  }

  // Backend-ul permite două meniuri pe aceeași dată, așa că verificăm din nou chiar înainte de creare.
  async function createMenu() {
    await run(
      "create",
      async () => {
        const existing = await api.kitchen.dailyMenuByDate(date).catch((e) => {
          if (isNotFound(e)) return null;
          throw e;
        });
        if (!existing) await api.kitchen.createDailyMenu(date);
      },
      `Meniul pentru ${friendlyDay(date)} a fost creat. Adaugă felurile.`,
    );
  }

  const add = (menuItemId: string, name: string) =>
    current && run(menuItemId, () => api.kitchen.addToMenu(current.id, menuItemId), `„${name}" a fost adăugat în meniu.`);

  const remove = (menuItemId: string, name: string) =>
    current && run(menuItemId, () => api.kitchen.removeFromMenu(current.id, menuItemId), `„${name}" a fost scos din meniu.`);

  const notInMenu = items.filter((i) => !inMenu.has(i.id));

  return (
    <section>
      <div className="toolbar">
        <div>
          <h1 className="h1">Meniul pentru {friendlyDay(date)}</h1>
          <p className="refresh-note">Studenții văd doar meniul creat, nu și sugestia.</p>
        </div>
        <div className="inline-controls">
          <div className="field">
            <label htmlFor="menu-date">Ziua</label>
            <input id="menu-date" type="date" min={today()} value={date} onChange={(e) => isCompleteDate(e.target.value) && setDate(e.target.value)} />
          </div>
        </div>
      </div>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      <ForecastGlance />

      <div className="split">
        {/* ---------- Meniul creat ---------- */}
        <div className="panel">
          <div className="split__title">
            <h2 className="h2">Meniul creat</h2>
            <span className={`tag ${current ? "tag--saved" : ""}`}>{current ? "Salvat · vizibil pentru studenți" : "Nu există încă"}</span>
          </div>

          {menu.state.kind === "loading" && <Loading />}
          {menu.state.kind === "error" && <ErrorState error={menu.state.error} onRetry={menu.reload} />}
          {menu.state.kind === "ready" && !current && (
            <Empty title={`Nu există încă meniu pentru ${friendlyDay(date)}.`}>
              <p>Creează-l, apoi adaugă felurile din sugestie sau din catalog.</p>
              <p style={{ marginTop: 12 }}>
                <button type="button" className="btn btn--primary" onClick={createMenu} disabled={busy === "create"}>
                  {busy === "create" ? "Se creează…" : "Creează meniul"}
                </button>
              </p>
            </Empty>
          )}
          {current && (
            <>
              {current.menuItemIds.length === 0 ? (
                <Empty title="Meniul e gol.">Adaugă felurile din sugestie sau din lista de mai jos.</Empty>
              ) : (
                <ul className="rows">
                  {current.menuItemIds.map((id) => {
                    const item = byId.get(id);
                    const name = item?.name ?? "Fel scos din catalog";
                    return (
                      <li key={id} className="row">
                        <div className="row__main">
                          <span className="row__title">{name}</span>
                          {item && <span className="row__sub num">{money(item.price, item.currency)}</span>}
                        </div>
                        <div className="row__side">
                          <button type="button" className="link link--muted" onClick={() => remove(id, name)} disabled={busy === id}>
                            Scoate
                          </button>
                        </div>
                      </li>
                    );
                  })}
                </ul>
              )}

              {notInMenu.length > 0 && (
                <form
                  className="inline-controls"
                  style={{ marginTop: 20 }}
                  onSubmit={(e) => {
                    e.preventDefault();
                    const item = byId.get(toAdd);
                    if (item) void add(item.id, item.name)?.then(() => setToAdd(""));
                  }}
                >
                  <div className="field" style={{ flex: 1, minWidth: 200 }}>
                    <label htmlFor="add-item">Adaugă din catalog</label>
                    <select id="add-item" value={toAdd} onChange={(e) => setToAdd(e.target.value)}>
                      <option value="">Alege un fel</option>
                      {notInMenu.map((i) => (
                        <option key={i.id} value={i.id}>
                          {i.name}
                        </option>
                      ))}
                    </select>
                  </div>
                  <button className="btn btn--secondary" disabled={!toAdd || busy === toAdd}>
                    Adaugă
                  </button>
                </form>
              )}
            </>
          )}
        </div>

        {/* ---------- Sugestia ---------- */}
        <div className="panel panel--dashed">
          <div className="split__title">
            <h2 className="h2">Sugestie</h2>
            <span className="tag tag--estimate">Doar o propunere · nu se salvează</span>
          </div>
          <p className="hint">
            Calculată din prognoza de vânzări, stocul actual și meniul de ieri. Datele istorice sunt sintetice.
          </p>

          <div className="inline-controls" style={{ marginTop: 12 }}>
            <div className="field">
              <label htmlFor="size">Câte feluri</label>
              <input
                id="size"
                type="number"
                min={MIN_SIZE}
                max={MAX_SIZE}
                value={size}
                onChange={(e) => {
                  const v = Number(e.target.value);
                  if (Number.isFinite(v)) setSize(Math.max(MIN_SIZE, Math.min(MAX_SIZE, Math.round(v))));
                }}
              />
            </div>
          </div>

          {!suggestionAllowed && (
            <Empty title="Sugestia e disponibilă doar pentru zilele de mâine până la 14 zile înainte.">
              Alege o altă zi din câmpul de sus.
            </Empty>
          )}
          {suggestionAllowed && suggestion.state.kind === "loading" && <ListSkeleton rows={4} label="Se calculează sugestia…" />}
          {suggestion.state.kind === "error" && <ErrorState error={suggestion.state.error} onRetry={suggestion.reload} />}
          {suggestion.state.kind === "ready" && suggestion.state.data && (
            <>
              {suggestion.state.data.items.length === 0 ? (
                <Empty title="Stocul actual nu acoperă niciun fel pentru această zi." />
              ) : (
                <>
                  <p className="chart-lead">
                    <strong>{[...suggestion.state.data.items].sort((a, b) => b.predictedPortions - a.predictedPortions)[0].name}</strong>{" "}
                    are cea mai mare cerere estimată pentru {friendlyDay(date)}.
                  </p>
                  <p className="hint">Cum se citește: lungimea barei = porțiile estimate; sub nume, de ce a fost ales felul.</p>
                  <BarList
                    label={`Feluri sugerate pentru ${friendlyDay(date)}, după porțiile estimate`}
                    unit="porții"
                    approx
                    rows={[...suggestion.state.data.items]
                      .sort((a, b) => b.predictedPortions - a.predictedPortions)
                      .map((s) => ({
                        key: s.menuItemId,
                        label: s.name,
                        value: s.predictedPortions,
                        sub: suggestionReason(s.reason),
                        badge: inMenu.has(s.menuItemId) ? <span className="in-menu">în meniu</span> : undefined,
                        action:
                          !inMenu.has(s.menuItemId) && current ? (
                            <button type="button" className="link" onClick={() => add(s.menuItemId, s.name)} disabled={busy === s.menuItemId}>
                              Adaugă în meniu
                            </button>
                          ) : undefined,
                      }))}
                  />
                </>
              )}
              {suggestion.state.data.items.length < size && suggestion.state.data.items.length > 0 && (
                <p className="hint">Au ieșit mai puține feluri decât ai cerut: stocul nu acoperă mai multe.</p>
              )}
              {!current && suggestion.state.data.items.length > 0 && (
                <p className="hint">Creează meniul ca să poți adăuga felurile sugerate.</p>
              )}
            </>
          )}
        </div>
      </div>
    </section>
  );
}

/**
 * „Ce se estimează" pentru pregătire: comenzile prezise pentru următoarele 3 zile
 * (GET /kitchen/forecast/orders?days=3), cu intervalul estimat. Prognoza începe a doua zi după ultimul
 * istoric, de aceea zilele sunt scrise explicit.
 */
function ForecastGlance() {
  const forecast = useAsync(() => api.forecast.orders(3), []);
  return (
    <section className="glance" aria-labelledby="glance-title">
      <div className="glance__head">
        <h2 id="glance-title" className="h3">
          Ce se estimează
        </h2>
        <span className="tag tag--estimate">Estimare</span>
      </div>
      {forecast.state.kind === "loading" && <ListSkeleton rows={1} label="Se încarcă prognoza…" />}
      {forecast.state.kind === "error" && <ErrorState error={forecast.state.error} onRetry={forecast.reload} />}
      {forecast.state.kind === "ready" && (
        <ul className="glance__days">
          {forecast.state.data.map((d) => (
            <li key={d.date} className="glance__day">
              <span className="glance__label">{friendlyDay(d.date)}</span>
              <span className="glance__value">
                ~<span className="num">{fmt(d.predictedOrders)}</span> comenzi
              </span>
              <span className="glance__range">
                interval estimat <span className="num">{fmt(d.lowerBound)}–{fmt(d.upperBound)}</span>
              </span>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
