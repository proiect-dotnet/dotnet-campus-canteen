import { useMemo, useState, type FormEvent } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import type { AdminSettings, AdminSettingsUpdate } from "../../api/types";
import { ErrorState, ListSkeleton, Notice } from "../../components/States";
import { useAsync } from "../../lib/useAsync";

// Pagina de setări operaționale: citește documentul efectiv (GET /api/v1/admin/settings),
// permite editarea pe secțiuni și salvează prin PUT doar câmpurile schimbate.
// Limitele de mai jos oglindesc validarea serverului (care răspunde oricum cu 400 la valori în afara lor).

/** Tasta „Secțiune:Câmp" din overriddenKeys pentru un câmp dat. */
type FieldKey = string;

type IntField = {
  kind: "int";
  label: string;
  /** cheia din overriddenKeys, ex. „Orders:OrderCutoffHour" */
  overrideKey: FieldKey;
  min: number;
  max?: number;
};

type BoolField = {
  kind: "bool";
  label: string;
  overrideKey: FieldKey;
};

type IntArrayField = {
  kind: "intArray";
  label: string;
  overrideKey: FieldKey;
  min: number;
  max: number;
  hint: string;
};

type Field = IntField | BoolField | IntArrayField;

/** O secțiune a documentului: cheia de top-level + câmpurile ei. */
interface Section {
  /** cheia din AdminSettings (ex. „orders") */
  group: keyof AdminSettingsUpdate;
  heading: string;
  description?: string;
  /** afișat în fruntea secțiunii dacă schimbările nu se aplică live */
  reseedNotice?: string;
  fields: Record<string, Field>;
}

const SECTIONS: Section[] = [
  {
    group: "pickupWindow",
    heading: "Interval de ridicare",
    description: "Câte comenzi pot fi programate într-un singur interval de ridicare.",
    fields: {
      maxOrdersPerWindow: { kind: "int", label: "Comenzi maxime per interval", overrideKey: "PickupWindow:MaxOrdersPerWindow", min: 1, max: 10000 },
    },
  },
  {
    group: "orders",
    heading: "Comenzi",
    description: "Ora până la care se pot plasa comenzi pentru ziua curentă.",
    fields: {
      orderCutoffHour: { kind: "int", label: "Ora de închidere", overrideKey: "Orders:OrderCutoffHour", min: 0, max: 23 },
      orderCutoffMinute: { kind: "int", label: "Minutul de închidere", overrideKey: "Orders:OrderCutoffMinute", min: 0, max: 59 },
    },
  },
  {
    group: "readyTime",
    heading: "Timp de pregătire",
    description: "Pragul „aproape gata” și verificarea în fundal a comenzilor expirate.",
    fields: {
      almostReadyThresholdMinutes: { kind: "int", label: "Prag „aproape gata” (minute)", overrideKey: "ReadyTime:AlmostReadyThresholdMinutes", min: 0 },
      backgroundCheckEnabled: { kind: "bool", label: "Verificare în fundal activă", overrideKey: "ReadyTime:BackgroundCheckEnabled" },
      backgroundCheckIntervalSeconds: { kind: "int", label: "Interval verificare (secunde)", overrideKey: "ReadyTime:BackgroundCheckIntervalSeconds", min: 1 },
    },
  },
  {
    group: "lastMinuteOffers",
    heading: "Oferte de ultim moment",
    description: "Reducerea și durata ofertelor din comenzile neridicate.",
    fields: {
      discountPercent: { kind: "int", label: "Reducere (%)", overrideKey: "LastMinuteOffers:DiscountPercent", min: 0, max: 100 },
      offerDurationMinutes: { kind: "int", label: "Durata ofertei (minute)", overrideKey: "LastMinuteOffers:OfferDurationMinutes", min: 1 },
    },
  },
  {
    group: "noShowPenalty",
    heading: "Penalizare neridicare",
    description: "Când și pentru cât timp se restricționează un cont care nu-și ridică comenzile.",
    fields: {
      noShowThreshold: { kind: "int", label: "Prag comenzi neridicate", overrideKey: "NoShowPenalty:NoShowThreshold", min: 1 },
      lookbackWindowDays: { kind: "int", label: "Fereastră de analiză (zile)", overrideKey: "NoShowPenalty:LookbackWindowDays", min: 1 },
      penaltyDurationDays: { kind: "int", label: "Durata penalizării (zile)", overrideKey: "NoShowPenalty:PenaltyDurationDays", min: 0 },
    },
  },
  {
    group: "dataSeeding",
    heading: "Populare date (seeding)",
    description: "Orele și minutele folosite la generarea comenzilor sintetice.",
    reseedNotice: "Aceste setări se aplică doar la următoarea repopulare a bazei (--recreate-db), nu pe traficul curent.",
    fields: {
      lunchHours: { kind: "intArray", label: "Ore de prânz", overrideKey: "DataSeeding:LunchHours", min: 0, max: 23, hint: "Ore 0–23, separate prin virgulă. Ex.: 11, 12, 13" },
      dinnerHours: { kind: "intArray", label: "Ore de cină", overrideKey: "DataSeeding:DinnerHours", min: 0, max: 23, hint: "Ore 0–23, separate prin virgulă. Ex.: 17, 18" },
      slotMinutes: { kind: "intArray", label: "Minute de slot", overrideKey: "DataSeeding:SlotMinutes", min: 0, max: 59, hint: "Minute 0–59, separate prin virgulă. Ex.: 0, 15, 30, 45" },
    },
  },
];

/** Valoarea de formular: text pentru numere/array, boolean pentru toggle. */
type FormValue = string | boolean;
type FormState = Record<string, FormValue>; // cheie „group.field"

const fieldId = (group: string, field: string) => `${group}.${field}`;

/** Construiește starea editabilă din documentul efectiv. */
function toFormState(doc: AdminSettings): FormState {
  const state: FormState = {};
  for (const section of SECTIONS) {
    const values = doc[section.group] as unknown as Record<string, unknown>;
    for (const [name, field] of Object.entries(section.fields)) {
      const id = fieldId(section.group, name);
      const raw = values[name];
      if (field.kind === "bool") state[id] = Boolean(raw);
      else if (field.kind === "intArray") state[id] = (raw as number[]).join(", ");
      else state[id] = String(raw);
    }
  }
  return state;
}

/** Parsează un text în number[] (gol => null). */
function parseIntArray(text: string): number[] | null {
  const parts = text.split(",").map((p) => p.trim()).filter((p) => p !== "");
  const nums = parts.map(Number);
  if (nums.some((n) => !Number.isInteger(n))) return null;
  return nums;
}

/** Validare pe câmp; întoarce mesajul de eroare sau null. */
function validateField(field: Field, value: FormValue): string | null {
  if (field.kind === "bool") return null;
  if (field.kind === "int") {
    const text = String(value).trim();
    if (text === "") return "Completează o valoare.";
    const n = Number(text);
    if (!Number.isInteger(n)) return "Folosește un număr întreg.";
    if (n < field.min) return `Minim ${field.min}.`;
    if (field.max !== undefined && n > field.max) return `Maxim ${field.max}.`;
    return null;
  }
  // intArray
  const text = String(value).trim();
  if (text === "") return "Adaugă cel puțin o valoare.";
  const nums = parseIntArray(text);
  if (nums === null) return "Folosește numere întregi, separate prin virgulă.";
  if (nums.length === 0) return "Adaugă cel puțin o valoare.";
  if (nums.some((n) => n < field.min || n > field.max)) return `Valorile trebuie să fie între ${field.min} și ${field.max}.`;
  return null;
}

/** Valoarea curentă a unui câmp din document, în forma de comparație cu formularul. */
function docValueAsForm(field: Field, raw: unknown): FormValue {
  if (field.kind === "bool") return Boolean(raw);
  if (field.kind === "intArray") return (raw as number[]).join(", ");
  return String(raw);
}

export function SettingsPage() {
  const settings = useAsync(() => api.admin.settings(), []);

  return (
    <section className="narrow-wide">
      <div className="toolbar">
        <div>
          <h1 className="h1">Setări operaționale</h1>
          <p className="refresh-note">
            Valorile aplicate acum. Câmpurile marcate „override activ” au o valoare salvată; „implicit” înseamnă valoarea din appsettings.json.
          </p>
        </div>
      </div>

      {settings.state.kind === "loading" && <ListSkeleton rows={8} label="Se încarcă setările…" />}
      {settings.state.kind === "error" && <ErrorState error={settings.state.error} onRetry={settings.reload} />}
      {settings.state.kind === "ready" && <SettingsForm doc={settings.state.data} onSaved={() => settings.refresh()} />}
    </section>
  );
}

function SettingsForm({ doc, onSaved }: { doc: AdminSettings; onSaved: () => Promise<void> | void }) {
  // Starea editabilă pornește din documentul efectiv. La un save reușit o resincronizăm din
  // documentul întors de server, iar badge-urile „override/implicit" vin direct din prop-ul `doc`
  // (reîmprospătat de părinte prin onSaved), deci se actualizează la următorul render.
  const [form, setForm] = useState<FormState>(() => toFormState(doc));
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  const overridden = useMemo(() => new Set(doc.overriddenKeys), [doc.overriddenKeys]);

  // Erori pe câmp.
  const errors = useMemo(() => {
    const map: Record<string, string | null> = {};
    for (const section of SECTIONS) {
      for (const [name, field] of Object.entries(section.fields)) {
        const id = fieldId(section.group, name);
        map[id] = validateField(field, form[id]);
      }
    }
    return map;
  }, [form]);

  const hasErrors = Object.values(errors).some(Boolean);

  function setValue(id: string, value: FormValue) {
    setForm((prev) => ({ ...prev, [id]: value }));
  }

  /** Construiește payload-ul PUT cu doar secțiunile/câmpurile schimbate față de document. */
  function buildPayload(): AdminSettingsUpdate | null {
    const payload: AdminSettingsUpdate = {};
    for (const section of SECTIONS) {
      const docValues = doc[section.group] as unknown as Record<string, unknown>;
      const changed: Record<string, unknown> = {};
      for (const [name, field] of Object.entries(section.fields)) {
        const id = fieldId(section.group, name);
        const current = form[id];
        if (current === docValueAsForm(field, docValues[name])) continue;
        if (field.kind === "bool") changed[name] = Boolean(current);
        else if (field.kind === "int") changed[name] = Number(String(current).trim());
        else changed[name] = parseIntArray(String(current)); // deja validat
      }
      if (Object.keys(changed).length > 0) {
        (payload as Record<string, unknown>)[section.group] = changed;
      }
    }
    return Object.keys(payload).length > 0 ? payload : null;
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (hasErrors) return;
    const payload = buildPayload();
    if (!payload) {
      setNotice({ tone: "success", text: "Nu ai schimbat nimic." });
      return;
    }
    setBusy(true);
    setNotice(null);
    try {
      const updated = await api.admin.updateSettings(payload);
      setForm(toFormState(updated));
      setNotice({ tone: "success", text: "Setările au fost salvate." });
      await onSaved();
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <form onSubmit={save} noValidate>
      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      {SECTIONS.map((section) => (
        <fieldset key={section.group} className="panel form settings-section">
          <legend className="h2">{section.heading}</legend>
          {section.description && <p className="hint">{section.description}</p>}
          {section.reseedNotice && (
            <p className="notice notice--warning settings-reseed" role="note">
              <span className="notice__mark" aria-hidden="true">!</span>
              <span className="notice__text">{section.reseedNotice}</span>
            </p>
          )}

          {Object.entries(section.fields).map(([name, field]) => {
            const id = fieldId(section.group, name);
            const error = errors[id];
            const isOverridden = overridden.has(field.overrideKey);
            const msgId = `${id}-msg`;
            return (
              <div key={id} className="field">
                <label htmlFor={id}>
                  {field.label}{" "}
                  <span
                    className={`badge ${isOverridden ? "badge--active" : "badge--closed"} settings-badge`}
                    title={isOverridden ? "Valoare salvată, diferită de implicit." : "Se folosește valoarea implicită din appsettings.json."}
                  >
                    {isOverridden ? "override activ" : "implicit"}
                  </span>
                </label>

                {field.kind === "bool" ? (
                  <label className="chip settings-toggle">
                    <input
                      id={id}
                      type="checkbox"
                      checked={form[id] === true}
                      onChange={(e) => setValue(id, e.target.checked)}
                    />
                    {form[id] === true ? "Activat" : "Dezactivat"}
                  </label>
                ) : field.kind === "int" ? (
                  <input
                    id={id}
                    type="number"
                    inputMode="numeric"
                    step={1}
                    min={field.min}
                    max={field.max}
                    value={String(form[id])}
                    aria-invalid={!!error}
                    aria-describedby={msgId}
                    onChange={(e) => setValue(id, e.target.value)}
                  />
                ) : (
                  <input
                    id={id}
                    type="text"
                    inputMode="numeric"
                    value={String(form[id])}
                    aria-invalid={!!error}
                    aria-describedby={msgId}
                    onChange={(e) => setValue(id, e.target.value)}
                  />
                )}

                {error ? (
                  <p id={msgId} className="field__error">
                    {error}
                  </p>
                ) : field.kind === "intArray" ? (
                  <p id={msgId} className="hint">
                    {field.hint}
                  </p>
                ) : (
                  <span id={msgId} className="visually-hidden" />
                )}
              </div>
            );
          })}
        </fieldset>
      ))}

      <div className="toolbar">
        <button type="submit" className="btn btn--primary" disabled={busy || hasErrors}>
          {busy ? "Se salvează…" : "Salvează setările"}
        </button>
      </div>
    </form>
  );
}
