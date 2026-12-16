import { useState, type KeyboardEvent } from "react";
import { useTranslation } from "react-i18next";

const MIN_LEN = 2;
const MAX_LEN = 40;

export function normalizeCustomAllergen(raw: string): string {
  return raw.trim().replace(/\s+/g, " ");
}

interface Props {
  id: string;
  label?: string;
  value: string[];
  onChange: (next: string[]) => void;
  hint?: string;
}

/** Câmp „Alt alergen...” + buton „+ Adaugă”, cu suport Enter, normalizare, deduplicare case-insensitive și tag-uri cu ×. */
export function CustomAllergensInput({ id, label, value, onChange, hint }: Props) {
  const { t } = useTranslation();
  const resolvedLabel = label ?? t("customAllergens.label");
  const resolvedHint = hint ?? t("customAllergens.hint", { min: MIN_LEN, max: MAX_LEN });
  const [draft, setDraft] = useState("");
  const [error, setError] = useState<string | null>(null);

  function addItem() {
    const cleaned = normalizeCustomAllergen(draft);
    if (!cleaned) {
      return;
    }
    if (cleaned.length < MIN_LEN || cleaned.length > MAX_LEN) {
      setError(t("customAllergens.lengthError", { min: MIN_LEN, max: MAX_LEN }));
      return;
    }
    if (value.some((existing) => existing.toLowerCase() === cleaned.toLowerCase())) {
      setError(t("customAllergens.duplicate"));
      return;
    }
    onChange([...value, cleaned]);
    setDraft("");
    setError(null);
  }

  function handleKeyDown(e: KeyboardEvent<HTMLInputElement>) {
    if (e.key === "Enter") {
      e.preventDefault();
      addItem();
    }
  }

  function removeItem(index: number) {
    onChange(value.filter((_, i) => i !== index));
  }

  return (
    <div className="field">
      <label htmlFor={id}>{resolvedLabel}</label>
      <div className="custom-allergen-row">
        <input
          id={id}
          type="text"
          value={draft}
          placeholder={t("customAllergens.placeholder")}
          maxLength={MAX_LEN}
          onChange={(e) => {
            setDraft(e.target.value);
            if (error) setError(null);
          }}
          onKeyDown={handleKeyDown}
          aria-invalid={!!error}
          aria-describedby={`${id}-msg`}
        />
        <button type="button" className="btn btn--secondary btn--small" onClick={addItem}>
          {t("customAllergens.add")}
        </button>
      </div>
      {value.length > 0 && (
        <ul className="custom-tags" aria-label={t("customAllergens.addedLabel")}>
          {value.map((tag, idx) => (
            <li key={tag.toLowerCase()} className="custom-tag">
              <span>{tag}</span>
              <button
                type="button"
                className="custom-tag__remove"
                onClick={() => removeItem(idx)}
                aria-label={t("customAllergens.removeAria", { tag })}
              >
                ×
              </button>
            </li>
          ))}
        </ul>
      )}
      <p id={`${id}-msg`} className={error ? "field__error" : "hint"}>
        {error ?? resolvedHint}
      </p>
    </div>
  );
}
