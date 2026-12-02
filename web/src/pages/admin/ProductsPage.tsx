import { useState, type FormEvent } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { allergenLabel, ingredientLabel, money } from "../../api/labels";
import { INGREDIENT_NAMES, type Currency, type Ingredient, type MenuItem } from "../../api/types";
import { Empty, ErrorState, ListSkeleton, Notice } from "../../components/States";
import { useAsync } from "../../lib/useAsync";

const CURRENCIES: { value: Currency; label: string }[] = [
  { value: 2, label: "RON" },
  { value: 1, label: "EUR" },
  { value: 0, label: "USD" },
];

/**
 * Produsele (felurile din catalog): listă, adăugare, schimbare de preț, ștergere.
 * Folosește /api/v2/kitchen/menuitem; scrierea cere rolul de bucătar sau admin.
 * Alergenii nu se aleg aici: backend-ul îi calculează din ingrediente.
 */
export function ProductsPage() {
  const items = useAsync(() => api.kitchen.menuItems(), []);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);
  const [priceFor, setPriceFor] = useState<string | null>(null);
  const [price, setPrice] = useState("");
  const [deleteFor, setDeleteFor] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function run(action: () => Promise<unknown>, success: string) {
    setBusy(true);
    setNotice(null);
    try {
      await action();
      setNotice({ tone: "success", text: success });
      setPriceFor(null);
      setDeleteFor(null);
      await items.refresh();
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err) });
    } finally {
      setBusy(false);
    }
  }

  const list = items.state.kind === "ready" ? [...items.state.data].sort((a, b) => a.name.localeCompare(b.name, "ro")) : [];
  const priceValue = Number(price.replace(",", "."));
  const priceError = price.trim() === "" || !Number.isFinite(priceValue) || priceValue < 0 ? "Scrie un preț de 0 sau mai mare." : null;

  return (
    <section>
      <div className="toolbar">
        <div>
          <h1 className="h1">Produse</h1>
          <p className="refresh-note">Felurile pe care bucătăria le poate pune în meniul zilei.</p>
        </div>
      </div>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      <div className="split split--wide-left">
        <div>
          {items.state.kind === "loading" && <ListSkeleton rows={6} label="Se încarcă produsele…" />}
          {items.state.kind === "error" && <ErrorState error={items.state.error} onRetry={items.reload} />}
          {items.state.kind === "ready" && list.length === 0 && <Empty title="Catalogul e gol. Adaugă primul fel din formular." />}
          {list.length > 0 && (
            <ul className="rows rows--bordered">
              {list.map((i: MenuItem) => (
                <li key={i.id} className="row">
                  <div className="row__main">
                    <span className="row__title">{i.name}</span>
                    <span className="row__sub">
                      {(i.ingredients ?? []).map((g) => ingredientLabel(g)).join(", ") || "fără ingrediente"}
                      {i.allergens && i.allergens.length > 0 && <> · alergeni: {i.allergens.map((a) => allergenLabel(a).toLowerCase()).join(", ")}</>}
                    </span>
                  </div>
                  <div className="row__side">
                    {priceFor === i.id ? (
                      <form
                        className="row-edit"
                        noValidate
                        onSubmit={(e) => {
                          e.preventDefault();
                          if (!priceError) void run(() => api.admin.setMenuItemPrice(i.id, priceValue, i.currency), `Prețul pentru „${i.name}" a fost schimbat.`);
                        }}
                      >
                        <label className="visually-hidden" htmlFor={`price-${i.id}`}>
                          Preț nou pentru {i.name}
                        </label>
                        <input id={`price-${i.id}`} inputMode="decimal" value={price} autoFocus aria-invalid={!!priceError} onChange={(e) => setPrice(e.target.value)} />
                        <button className="btn btn--primary btn--small" disabled={busy || !!priceError}>
                          Salvează
                        </button>
                        <button type="button" className="link" onClick={() => setPriceFor(null)}>
                          Renunță
                        </button>
                      </form>
                    ) : deleteFor === i.id ? (
                      <span className="confirm confirm--inline" role="group" aria-label={`Confirmă ștergerea: ${i.name}`}>
                        <span>Se scoate și din meniurile zilei.</span>
                        <button type="button" className="btn btn--danger btn--small" disabled={busy} onClick={() => run(() => api.admin.deleteMenuItem(i.id), `„${i.name}" a fost șters.`)}>
                          Da, șterge
                        </button>
                        <button type="button" className="link" onClick={() => setDeleteFor(null)}>
                          Nu
                        </button>
                      </span>
                    ) : (
                      <>
                        <span className="num price">{money(i.price, i.currency)}</span>
                        <button
                          type="button"
                          className="link"
                          onClick={() => {
                            setPriceFor(i.id);
                            setDeleteFor(null);
                            setPrice(String(i.price));
                          }}
                        >
                          Preț <span className="visually-hidden">pentru {i.name}</span>
                        </button>
                        <button type="button" className="link link--muted" onClick={() => { setDeleteFor(i.id); setPriceFor(null); }}>
                          Șterge <span className="visually-hidden">{i.name}</span>
                        </button>
                      </>
                    )}
                  </div>
                </li>
              ))}
            </ul>
          )}
        </div>

        <NewProductForm
          busy={busy}
          onCreate={(item) => run(() => api.admin.createMenuItem(item), `„${item.name}" a fost adăugat în catalog.`)}
        />
      </div>
    </section>
  );
}

function NewProductForm({
  busy,
  onCreate,
}: {
  busy: boolean;
  onCreate: (item: { name: string; price: number; currency: Currency; description?: string; ingredients: Ingredient[] }) => Promise<void>;
}) {
  const [name, setName] = useState("");
  const [price, setPrice] = useState("");
  const [currency, setCurrency] = useState<Currency>(2);
  const [description, setDescription] = useState("");
  const [ingredients, setIngredients] = useState<Ingredient[]>([]);
  const [touched, setTouched] = useState(false);

  const priceValue = Number(price.replace(",", "."));
  const errors = {
    name: name.trim() ? null : "Scrie numele felului.",
    price: price.trim() !== "" && Number.isFinite(priceValue) && priceValue >= 0 ? null : "Scrie un preț de 0 sau mai mare.",
    ingredients: ingredients.length > 0 ? null : "Alege cel puțin un ingredient (din ele se calculează stocul și alergenii).",
  };
  const invalid = Object.values(errors).some(Boolean);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setTouched(true);
    if (invalid) return;
    await onCreate({ name: name.trim(), price: priceValue, currency, description: description.trim() || undefined, ingredients });
    setName("");
    setPrice("");
    setDescription("");
    setIngredients([]);
    setTouched(false);
  }

  return (
    <form className="panel form" onSubmit={submit} noValidate aria-labelledby="new-product">
      <h2 id="new-product" className="h2">
        Fel nou
      </h2>
      <div className="field">
        <label htmlFor="p-name">Nume</label>
        <input id="p-name" value={name} onChange={(e) => setName(e.target.value)} aria-invalid={touched && !!errors.name} aria-describedby="p-name-msg" />
        {touched && errors.name && (
          <p id="p-name-msg" className="field__error">
            {errors.name}
          </p>
        )}
      </div>
      <div className="field-row">
        <div className="field">
          <label htmlFor="p-price">Preț</label>
          <input id="p-price" inputMode="decimal" value={price} onChange={(e) => setPrice(e.target.value)} aria-invalid={touched && !!errors.price} aria-describedby="p-price-msg" />
          {touched && errors.price && (
            <p id="p-price-msg" className="field__error">
              {errors.price}
            </p>
          )}
        </div>
        <div className="field">
          <label htmlFor="p-currency">Monedă</label>
          <select id="p-currency" value={currency} onChange={(e) => setCurrency(Number(e.target.value) as Currency)}>
            {CURRENCIES.map((c) => (
              <option key={c.value} value={c.value}>
                {c.label}
              </option>
            ))}
          </select>
        </div>
      </div>
      <div className="field">
        <label htmlFor="p-desc">Descriere (opțional)</label>
        <input id="p-desc" value={description} onChange={(e) => setDescription(e.target.value)} />
      </div>
      <fieldset className="chips" aria-describedby="p-ingr-msg">
        <legend>Ingrediente</legend>
        {INGREDIENT_NAMES.map((_, value) => (
          <label key={value} className="chip">
            <input
              type="checkbox"
              checked={ingredients.includes(value)}
              onChange={(e) => setIngredients((prev) => (e.target.checked ? [...prev, value] : prev.filter((x) => x !== value)))}
            />
            {ingredientLabel(value)}
          </label>
        ))}
      </fieldset>
      <p id="p-ingr-msg" className={touched && errors.ingredients ? "field__error" : "hint"}>
        {touched && errors.ingredients ? errors.ingredients : "Câte o unitate din fiecare ingredient pe porție."}
      </p>
      <button className="btn btn--primary btn--block" disabled={busy}>
        Adaugă în catalog
      </button>
    </form>
  );
}
