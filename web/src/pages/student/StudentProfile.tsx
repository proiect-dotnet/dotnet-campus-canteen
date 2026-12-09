import { useState, type FormEvent } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { allergenLabel } from "../../api/labels";
import { ALLERGEN_NAMES, type Allergen } from "../../api/types";
import { CustomAllergensInput } from "../../components/CustomAllergensInput";
import { Notice } from "../../components/States";
import { useRefreshStudent, useStudent } from "./StudentArea";

const PHONE = /^\+?[0-9][0-9 .-]{5,19}$/;

/** Editarea profilului studentului logat: telefon + alergii standard + alergeni custom. */
export function StudentProfile() {
  const student = useStudent();
  const refreshStudent = useRefreshStudent();

  const [phone, setPhone] = useState(student.phoneNumber);
  const [allergies, setAllergies] = useState<Allergen[]>(student.allergies ?? []);
  const [customAllergies, setCustomAllergies] = useState<string[]>(student.customAllergies ?? []);
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  const phoneError = !phone.trim()
    ? "Scrie numărul de telefon."
    : !PHONE.test(phone.trim())
      ? "Folosește doar cifre, spații, puncte sau cratime (ex.: 0722 123 456)."
      : null;

  async function submit(e: FormEvent) {
    e.preventDefault();
    setTouched(true);
    setNotice(null);
    if (phoneError) return;

    setBusy(true);
    try {
      const updated = await api.student.updateProfile(phone.trim(), allergies, customAllergies);
      setAllergies(updated.allergies);
      setCustomAllergies(updated.customAllergies);
      await refreshStudent();
      setNotice({ tone: "success", text: "Profilul și alergiile au fost actualizate." });
    } catch (err) {
      setNotice({ tone: "error", text: errorMessage(err) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="narrow">
      <h1 className="h1">Profilul meu</h1>
      <p className="lead">
        {student.firstName} {student.lastName} · Actualizează datele de contact și alergiile tale.
      </p>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      <form className="form" onSubmit={submit} noValidate>
        <div className="field">
          <label htmlFor="edit-phone">Telefon</label>
          <input
            id="edit-phone"
            type="tel"
            autoComplete="tel"
            inputMode="tel"
            value={phone}
            onChange={(e) => setPhone(e.target.value)}
            onBlur={() => setTouched(true)}
            aria-invalid={touched && !!phoneError}
            aria-describedby="edit-phone-msg"
          />
          <p id="edit-phone-msg" className={touched && phoneError ? "field__error" : "hint"}>
            {touched && phoneError ? phoneError : "Îl folosește cantina doar dacă e o problemă cu comanda ta."}
          </p>
        </div>

        <fieldset className="chips" aria-describedby="edit-allergies-hint">
          <legend>Alergii standard (opțional)</legend>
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
        <p id="edit-allergies-hint" className="hint">
          Te avertizăm înainte să comanzi un fel care conține unul dintre ei.
        </p>

        <CustomAllergensInput id="edit-custom-allergens" value={customAllergies} onChange={setCustomAllergies} />

        <button className="btn btn--primary btn--block" disabled={busy}>
          {busy ? "Se salvează…" : "Salvează modificările"}
        </button>
      </form>
    </section>
  );
}
