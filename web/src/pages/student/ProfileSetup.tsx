import { useState, type FormEvent } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { allergenLabel } from "../../api/labels";
import { ALLERGEN_NAMES, type Allergen, type Me } from "../../api/types";
import { CustomAllergensInput } from "../../components/CustomAllergensInput";
import { Notice } from "../../components/States";

const PHONE = /^\+?[0-9][0-9 .-]{5,19}$/;

/** Prima intrare a unui student: legăm contul de un profil (telefon + alergii). Numele vine din cont. */
export function ProfileSetup({ me, onDone }: { me: Me; onDone: () => void }) {
  const [phone, setPhone] = useState("");
  const [touched, setTouched] = useState(false);
  const [allergies, setAllergies] = useState<Allergen[]>([]);
  const [customAllergies, setCustomAllergies] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const phoneError = !phone.trim()
    ? "Scrie numărul de telefon."
    : !PHONE.test(phone.trim())
      ? "Folosește doar cifre, spații, puncte sau cratime (ex.: 0722 123 456)."
      : null;

  async function submit(e: FormEvent) {
    e.preventDefault();
    setTouched(true);
    if (phoneError) return;
    setBusy(true);
    setError(null);
    try {
      await api.student.createProfile(phone.trim(), allergies, customAllergies);
      onDone();
    } catch (err) {
      setError(errorMessage(err));
      setBusy(false);
    }
  }

  const name = [me.firstName, me.lastName].filter(Boolean).join(" ");

  return (
    <section className="narrow">
      <p className="eyebrow">Un singur pas</p>
      <h1 className="h1">Bun venit{name ? `, ${me.firstName}` : ""}</h1>
      <p className="lead">Înainte de prima comandă, completează telefonul și, dacă ai, alergiile.</p>

      <form className="form" onSubmit={submit} noValidate>
        <div className="field">
          <label htmlFor="phone">Telefon</label>
          <input
            id="phone"
            type="tel"
            autoComplete="tel"
            inputMode="tel"
            value={phone}
            onChange={(e) => setPhone(e.target.value)}
            onBlur={() => setTouched(true)}
            aria-invalid={touched && !!phoneError}
            aria-describedby="phone-msg"
          />
          <p id="phone-msg" className={touched && phoneError ? "field__error" : "hint"}>
            {touched && phoneError ? phoneError : "Îl folosește cantina doar dacă e o problemă cu comanda ta."}
          </p>
        </div>

        <fieldset className="chips" aria-describedby="allergies-hint">
          <legend>Alergii (opțional)</legend>
          {ALLERGEN_NAMES.map((_, value) => (
            <label key={value} className="chip">
              <input
                type="checkbox"
                checked={allergies.includes(value)}
                onChange={(e) => setAllergies((prev) => (e.target.checked ? [...prev, value] : prev.filter((a) => a !== value)))}
              />
              {allergenLabel(value)}
            </label>
          ))}
        </fieldset>
        <p id="allergies-hint" className="hint">
          Te avertizăm înainte să comanzi un fel care conține unul dintre ei.
        </p>

        <CustomAllergensInput id="setup-custom-allergens" value={customAllergies} onChange={setCustomAllergies} />

        {error && <Notice tone="error">{error}</Notice>}
        <button className="btn btn--primary btn--block" disabled={busy}>
          {busy ? "Se salvează…" : "Salvează și vezi meniul"}
        </button>
      </form>
    </section>
  );
}
