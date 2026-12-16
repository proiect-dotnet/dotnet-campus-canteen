// Configurarea i18next pentru interfață. O singură sursă de adevăr pentru limbă e contextul
// DisplaySettings (vezi DisplaySettings.tsx), care citește/scrie localStorage și cheamă
// i18n.changeLanguage; de aceea nu folosim aici un language detector separat.
import i18n from "i18next";
import { initReactI18next } from "react-i18next";
import en from "./en.json";
import ro from "./ro.json";

export const SUPPORTED_LANGUAGES = ["ro", "en"] as const;
export type Language = (typeof SUPPORTED_LANGUAGES)[number];

export const resources = {
  ro: { translation: ro },
  en: { translation: en },
} as const;

void i18n.use(initReactI18next).init({
  resources,
  lng: "ro",
  fallbackLng: "ro",
  supportedLngs: SUPPORTED_LANGUAGES,
  defaultNS: "translation",
  interpolation: {
    // React protejează deja de XSS la randare.
    escapeValue: false,
  },
});

export default i18n;
