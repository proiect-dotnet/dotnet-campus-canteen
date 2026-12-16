// Preferințele de afișare: limba interfeței și moneda în care se arată prețurile.
// Alegerea e salvată în localStorage și sincronizată cu i18next. Cursul de schimb (EUR→RON)
// e adus o dată de la backend și ținut în context, ca `money()` să poată converti RON→EUR.
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import { api } from "../api/client";
import type { DisplayCurrency, MoneyDisplay } from "../api/labels";
import { money as formatMoney } from "../api/labels";
import type { Currency } from "../api/types";
import i18n, { SUPPORTED_LANGUAGES, type Language } from "./index";

/** Când cursul live nu a sosit încă, folosim fallback-ul backend-ului (RON pentru 1 EUR). */
const FALLBACK_RON_PER_EUR = 5.0;

const LANGUAGE_KEY = "cc.language";
const CURRENCY_KEY = "cc.currency";

/** Locale-ul de formatare (Intl) pentru fiecare limbă. */
const LOCALE: Record<Language, string> = { ro: "ro-RO", en: "en-US" };

/** Locale-ul Intl pentru o limbă dată (ex. numere, date formatate în afara `money`). */
export function localeFor(language: Language): string {
  return LOCALE[language];
}

function isLanguage(value: string | null): value is Language {
  return value !== null && (SUPPORTED_LANGUAGES as readonly string[]).includes(value);
}

function isCurrency(value: string | null): value is DisplayCurrency {
  return value === "RON" || value === "EUR";
}

function readStored<T extends string>(key: string, fallback: T, guard: (v: string | null) => v is T): T {
  try {
    const stored = window.localStorage.getItem(key);
    return guard(stored) ? stored : fallback;
  } catch {
    return fallback;
  }
}

function writeStored(key: string, value: string): void {
  try {
    window.localStorage.setItem(key, value);
  } catch {
    // localStorage poate fi indisponibil (mod privat); preferința rămâne doar pe sesiunea curentă.
  }
}

interface DisplaySettingsValue {
  language: Language;
  currency: DisplayCurrency;
  /** RON pentru 1 EUR (cursul live sau fallback-ul 5.0 până se încarcă). */
  ronPerEur: number;
  /** De unde vine cursul: „Live" sau „Fallback"; null cât timp se încarcă. */
  rateSource: "Live" | "Fallback" | null;
  setLanguage: (language: Language) => void;
  setCurrency: (currency: DisplayCurrency) => void;
}

const DisplaySettingsContext = createContext<DisplaySettingsValue | null>(null);

export function DisplaySettingsProvider({ children }: { children: ReactNode }) {
  const [language, setLanguageState] = useState<Language>(() => readStored(LANGUAGE_KEY, "ro", isLanguage));
  const [currency, setCurrencyState] = useState<DisplayCurrency>(() => readStored(CURRENCY_KEY, "RON", isCurrency));
  const [ronPerEur, setRonPerEur] = useState<number>(FALLBACK_RON_PER_EUR);
  const [rateSource, setRateSource] = useState<"Live" | "Fallback" | null>(null);

  // Ține i18next aliniat cu limba aleasă și actualizează <html lang> (hifenare, cititoare de ecran).
  useEffect(() => {
    if (i18n.language !== language) void i18n.changeLanguage(language);
    document.documentElement.lang = language;
  }, [language]);

  // Cursul de schimb e adus o singură dată; afișarea EUR cade pe fallback până sosește.
  useEffect(() => {
    let cancelled = false;
    api
      .exchangeRate()
      .then((rate) => {
        if (cancelled) return;
        if (Number.isFinite(rate.ronPerEur) && rate.ronPerEur > 0) setRonPerEur(rate.ronPerEur);
        setRateSource(rate.source);
      })
      .catch(() => {
        // Lăsăm fallback-ul 5.0; prețurile EUR sunt orientative până revine cursul.
      });
    return () => {
      cancelled = true;
    };
  }, []);

  const setLanguage = useCallback((next: Language) => {
    setLanguageState(next);
    writeStored(LANGUAGE_KEY, next);
  }, []);

  const setCurrency = useCallback((next: DisplayCurrency) => {
    setCurrencyState(next);
    writeStored(CURRENCY_KEY, next);
  }, []);

  const value = useMemo<DisplaySettingsValue>(
    () => ({ language, currency, ronPerEur, rateSource, setLanguage, setCurrency }),
    [language, currency, ronPerEur, rateSource, setLanguage, setCurrency],
  );

  return <DisplaySettingsContext.Provider value={value}>{children}</DisplaySettingsContext.Provider>;
}

export function useDisplaySettings(): DisplaySettingsValue {
  const ctx = useContext(DisplaySettingsContext);
  if (!ctx) throw new Error("useDisplaySettings trebuie folosit în interiorul DisplaySettingsProvider");
  return ctx;
}

/**
 * Formatare de bani legată de preferințele curente: `m(value, currency)` convertește RON→EUR
 * și formatează în limba aleasă. Semnătura imită `money()`, ca paginile să înlocuiască ușor.
 */
export function useMoney(): (value: number, currency: Currency) => string {
  const { currency, language, ronPerEur } = useDisplaySettings();
  return useCallback(
    (value: number, sourceCurrency: Currency) => {
      const display: MoneyDisplay = { currency, locale: LOCALE[language], ronPerEur };
      return formatMoney(value, sourceCurrency, display);
    },
    [currency, language, ronPerEur],
  );
}
