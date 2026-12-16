import { useTranslation } from "react-i18next";
import type { DisplayCurrency } from "../api/labels";
import { useDisplaySettings } from "../i18n/DisplaySettings";
import type { Language } from "../i18n";

/** Comută în antet limba interfeței și moneda de afișare. Alegerea se salvează în localStorage. */
export function LanguageCurrencySwitcher() {
  const { t } = useTranslation();
  const { language, currency, setLanguage, setCurrency } = useDisplaySettings();

  return (
    <div className="switcher" role="group" aria-label={`${t("switcher.language")} / ${t("switcher.currency")}`}>
      <label className="switcher__field">
        <span className="visually-hidden">{t("switcher.language")}</span>
        <select
          className="switcher__select"
          value={language}
          onChange={(e) => setLanguage(e.target.value as Language)}
        >
          <option value="ro">{t("switcher.languageRo")}</option>
          <option value="en">{t("switcher.languageEn")}</option>
        </select>
      </label>
      <label className="switcher__field">
        <span className="visually-hidden">{t("switcher.currency")}</span>
        <select
          className="switcher__select"
          value={currency}
          onChange={(e) => setCurrency(e.target.value as DisplayCurrency)}
        >
          <option value="RON">{t("switcher.currencyRon")}</option>
          <option value="EUR">{t("switcher.currencyEur")}</option>
        </select>
      </label>
    </div>
  );
}
