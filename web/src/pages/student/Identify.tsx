import { useState, type FormEvent } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { allergenLabel } from "../../api/labels";
import { ALLERGEN_NAMES, type Allergen } from "../../api/types";
import { Notice } from "../../components/States";

/** Fără login: studentul se „identifică" după numărul de telefon sau își creează profil. */
export function Identify({ onIdentified }: { onIdentified: (id: string) => void }) {
  const [mode, setMode] = useState<"phone" | "create">("phone");
  const [phone, setPhone] = useState("");
  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [allergies, setAllergies] = useState<Allergen[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function lookup(e: FormEvent) {
    e.preventDefault();
    if (!phone.trim()) return setError("Scrie numărul de telefon.");
    setBusy(true);
    setError(null);
    try {
      const student = await api.student.byPhone(phone.trim());
      onIdentified(student.id);
    } catch (err) {
      setError(errorMessage(err, "studentLookup"));
    } finally {
      setBusy(false);
    }
  }

  async function create(e: FormEvent) {
    e.preventDefault();
    if (!firstName.trim() || !lastName.trim() || !phone.trim()) {
      return setError("Completează prenumele, numele și telefonul.");
    }
    setBusy(true);
    setError(null);
    try {
      const { id } = await api.student.create(firstName.trim(), lastName.trim(), phone.trim(), allergies);
      onIdentified(id);
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="narrow">
      <h1 className="h1">Comandă de la cantină</h1>
      <p className="lead">
        Alegi felurile dimineața, până la 10:00, și le ridici la ora care îți convine.
      </p>

      {mode === "phone" ? (
        <form className="form" onSubmit={lookup} noValidate>
          <div className="field">
            <label htmlFor="phone">Numărul tău de telefon</label>
            <input
              id="phone"
              type="tel"
              autoComplete="tel"
              inputMode="tel"
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
              placeholder="ex.: +1-555-123-4567"
              aria-describedby="phone-hint"
            />
            <p id="phone-hint" className="hint">
              Exact cum l-ai trecut în profil, cu prefix și cratime.
            </p>
          </div>
          {error && <Notice tone="error">{error}</Notice>}
          <button className="btn btn--primary btn--block" disabled={busy}>
            {busy ? "Se caută…" : "Continuă"}
          </button>
          <p className="form__alt">
            Nu ai profil?{" "}
            <button type="button" className="link" onClick={() => { setMode("create"); setError(null); }}>
              Creează-l
            </button>
          </p>
        </form>
      ) : (
        <form className="form" onSubmit={create} noValidate>
          <div className="field-row">
            <div className="field">
              <label htmlFor="first">Prenume</label>
              <input id="first" autoComplete="given-name" value={firstName} onChange={(e) => setFirstName(e.target.value)} />
            </div>
            <div className="field">
              <label htmlFor="last">Nume</label>
              <input id="last" autoComplete="family-name" value={lastName} onChange={(e) => setLastName(e.target.value)} />
            </div>
          </div>
          <div className="field">
            <label htmlFor="phone-new">Telefon</label>
            <input id="phone-new" type="tel" autoComplete="tel" inputMode="tel" value={phone} onChange={(e) => setPhone(e.target.value)} />
          </div>
          <fieldset className="chips" aria-describedby="allergies-hint">
            <legend>Alergii (opțional)</legend>
            {ALLERGEN_NAMES.map((_, value) => (
              <label key={value} className="chip">
                <input
                  type="checkbox"
                  checked={allergies.includes(value)}
                  onChange={(e) =>
                    setAllergies((prev) => (e.target.checked ? [...prev, value] : prev.filter((a) => a !== value)))
                  }
                />
                {allergenLabel(value)}
              </label>
            ))}
          </fieldset>
          <p id="allergies-hint" className="hint">
            Te avertizăm înainte să comanzi un fel care conține unul dintre ei.
          </p>
          {error && <Notice tone="error">{error}</Notice>}
          <button className="btn btn--primary btn--block" disabled={busy}>
            {busy ? "Se creează…" : "Creează profilul"}
          </button>
          <p className="form__alt">
            Ai deja profil?{" "}
            <button type="button" className="link" onClick={() => { setMode("phone"); setError(null); }}>
              Intră cu telefonul
            </button>
          </p>
        </form>
      )}
    </section>
  );
}
