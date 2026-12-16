// Singurul loc unde numerele din API devin texte în română.
import {
  ALLERGEN_NAMES,
  INGREDIENT_NAMES,
  OrderStatus,
  type AllergenName,
  type Currency,
  type IngredientName,
} from "./types";

export type StatusTone = "neutral" | "active" | "soon" | "done" | "closed" | "problem";

interface StatusInfo {
  label: string;
  /** Text scurt pentru cititoarele de ecran și pentru context. */
  hint: string;
  /** Simbol afișat lângă etichetă, ca informația să nu depindă doar de culoare. */
  symbol: string;
  tone: StatusTone;
}

export const STATUS: Record<OrderStatus, StatusInfo> = {
  [OrderStatus.Placed]: { label: "Plasată", hint: "Așteaptă confirmarea bucătăriei", symbol: "○", tone: "neutral" },
  [OrderStatus.Cooking]: { label: "Se gătește", hint: "Bucătăria o pregătește", symbol: "◔", tone: "active" },
  [OrderStatus.AlmostReady]: { label: "Aproape gata", hint: "Mai sunt câteva minute", symbol: "◕", tone: "soon" },
  [OrderStatus.Ready]: { label: "Gata de ridicat", hint: "Te așteaptă la ghișeu", symbol: "●", tone: "done" },
  [OrderStatus.PickedUp]: { label: "Ridicată", hint: "Comanda a fost ridicată. Poftă bună!", symbol: "✓", tone: "closed" },
  [OrderStatus.NoShow]: { label: "Neridicată", hint: "Nu a fost ridicată la timp", symbol: "!", tone: "problem" },
  [OrderStatus.Cancelled]: { label: "Anulată", hint: "Comanda a fost anulată", symbol: "×", tone: "closed" },
};

/** Firul de status arătat studentului (ordinea reală din Domain/Orders/Order.cs). */
export const STUDENT_TRACK: OrderStatus[] = [
  OrderStatus.Placed,
  OrderStatus.Cooking,
  OrderStatus.AlmostReady,
  OrderStatus.Ready,
  OrderStatus.PickedUp,
];

export const ACTIVE_STATUSES: OrderStatus[] = [
  OrderStatus.Placed,
  OrderStatus.Cooking,
  OrderStatus.AlmostReady,
  OrderStatus.Ready,
];

const INGREDIENT_RO: Record<IngredientName, string> = {
  Potato: "Cartofi",
  Bread: "Pâine",
  Ketchup: "Ketchup",
  Mayo: "Maioneză",
  Chicken: "Pui",
  Cheese: "Brânză",
  Lettuce: "Salată verde",
  Tomato: "Roșii",
  Bun: "Chiflă",
  BeefPatty: "Chiftea de vită",
  Egg: "Ou",
  Rice: "Orez",
};

/** Acceptă atât numărul (majoritatea endpoint-urilor), cât și numele (forecast/stock-needs). */
export function ingredientLabel(value: number | IngredientName): string {
  const name = typeof value === "number" ? INGREDIENT_NAMES[value] : value;
  return name ? INGREDIENT_RO[name] : String(value);
}

const ALLERGEN_RO: Record<AllergenName, string> = {
  Gluten: "Gluten",
  Dairy: "Lactate",
  Eggs: "Ouă",
  Peanuts: "Arahide",
  TreeNuts: "Fructe cu coajă",
  Soy: "Soia",
  Fish: "Pește",
  Crustaceans: "Crustacee",
  Molluscs: "Moluște",
  Celery: "Țelină",
  Mustard: "Muștar",
  Sesame: "Susan",
  Sulphites: "Sulfiți",
  Lupin: "Lupin",
};

/** Acceptă numărul din API (majoritatea răspunsurilor) sau numele din mesajele de eroare. */
export function allergenLabel(value: number | string): string {
  const name = typeof value === "number" ? ALLERGEN_NAMES[value] : value;
  return (name && ALLERGEN_RO[name as AllergenName]) || String(value);
}

export function ingredientName(value: number): IngredientName {
  return INGREDIENT_NAMES[value];
}

// Motivele vin din Domain/MenuSuggestions/DailyMenuSelector.cs, unite prin ", ".
const REASON_RO: Record<string, string> = {
  "high predicted demand": "cerere prezisă mare",
  "moderate predicted demand": "cerere prezisă medie",
  "low predicted demand": "cerere prezisă mică",
  "uses ingredients we have plenty of": "folosește ingrediente pe care le avem din belșug",
  "not on yesterday's menu": "nu a fost în meniul de ieri",
  "also on yesterday's menu (not enough other items)": "a fost și ieri în meniu (nu sunt destule alte feluri)",
  "quick to prepare (balances the slower dishes)": "se pregătește repede (echilibrează felurile lente)",
};

// Motivul adăugat de factorul de rating: „student rating 2.4/5, moved down" (MenuItemRatingAdjustment.Describe).
const RATING_REASON = /^student rating (\d+(?:\.\d+)?)\/5, moved (up|down)/;

export function suggestionReason(reason: string): string {
  // Fragmentele conțin ele însele virgule doar în paranteze, deci despărțim atent.
  const known = Object.keys(REASON_RO);
  const parts: string[] = [];
  let rest = reason;
  while (rest.length > 0) {
    const rating = RATING_REASON.exec(rest);
    if (rating) {
      const score = Number(rating[1]).toLocaleString("ro-RO", { minimumFractionDigits: 1, maximumFractionDigits: 1 });
      parts.push(`nota medie de la studenți ${score}, ${rating[2] === "up" ? "urcat" : "coborât"} în listă`);
      rest = rest.slice(rating[0].length).replace(/^,\s*/, "");
      continue;
    }
    const hit = known.find((k) => rest.startsWith(k));
    if (!hit) {
      parts.push(rest);
      break;
    }
    parts.push(REASON_RO[hit]);
    rest = rest.slice(hit.length).replace(/^,\s*/, "");
  }
  const text = parts.join(", ");
  return text.charAt(0).toUpperCase() + text.slice(1);
}

const CURRENCY_CODE: Record<Currency, string> = { 0: "USD", 1: "EUR", 2: "RON" };

export function money(value: number, currency: Currency): string {
  return new Intl.NumberFormat("ro-RO", {
    style: "currency",
    currency: CURRENCY_CODE[currency] ?? "USD",
    minimumFractionDigits: 2,
  }).format(value);
}
