// Singurul loc unde erorile API-ului devin mesaje pe înțelesul utilizatorului.
// Backend-ul trimite doar codul HTTP + un text tehnic în engleză (fără cod de eroare),
// așa că recunoaștem cazurile cunoscute după fragmente din text și cădem pe codul HTTP.
import { ApiError } from "./client";
import { formatTime } from "../lib/dates";
import { allergenLabel } from "./labels";

export function formatPenaltyDateTime(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return d.toLocaleString("ro-RO", {
    day: "numeric",
    month: "long",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

export type ErrorContext =
  | "default"
  | "studentLookup"
  | "dailyMenu"
  | "placeOrder"
  | "cancelOrder"
  | "statusChange";

const ALLERGEN_CONFLICT = /MenuItem '(.+)' contains allergens matching student's allergies: (.+)$/i;

const RULES: { match: RegExp; message: (m: RegExpMatchArray) => string }[] = [
  {
    match: ALLERGEN_CONFLICT,
    message: (m) =>
      `„${m[1]}" conține ${m[2].split(/,\s*/).map((a) => allergenLabel(a).toLowerCase()).join(", ")}, ` +
      "pe care le-ai trecut la alergii.",
  },
  {
    match: /temporarily suspended due to (\d+) no-show orders.*expires at (\S+?)\.?$/i,
    message: (m) =>
      `Nu poți comanda deocamdată: ai ${m[1]} comenzi neridicate în ultimele 30 de zile. ` +
      `Poți comanda din nou începând cu ${formatPenaltyDateTime(m[2])}.`,
  },
  {
    match: /StudentSuspendedDueToNoShows/i,
    message: () =>
      "Nu poți comanda deocamdată: contul este restricționat temporar din cauza comenzilor neridicate din ultimele 30 de zile.",
  },
  { match: /Invalid allergen/i, message: () => "Unul dintre alergenii aleși nu e recunoscut." },
  {
    match: /Custom allergen .* must be between/i,
    message: () => "Alergenul personalizat trebuie să aibă între 2 și 40 de caractere.",
  },
  {
    match: /Invalid dietary tag/i,
    message: () => "Una dintre etichetele dietetice nu este validă.",
  },
  {
    match: /Feedback for Order .* has already been submitted/i,
    message: () => "Ai evaluat deja această comandă.",
  },
  {
    match: /Feedback can only be submitted for PickedUp orders/i,
    message: () => "Poți evalua doar comenzile care au fost ridicate.",
  },
  {
    match: /Feedback score must be between/i,
    message: () => "Alege un rating între 1 și 5 stele.",
  },
  {
    match: /Feedback comment cannot exceed/i,
    message: () => "Comentariul nu poate depăși 500 de caractere.",
  },
  {
    match: /Orders close at/i,
    message: () => "Comenzile pentru azi se închid la 10:00. Poți comanda pentru mâine.",
  },
  {
    match: /cancellation is only allowed before/i,
    message: () => "Comenzile pentru azi se pot anula doar până la 10:00.",
  },
  {
    match: /Closest available pickup window is (\S+)/i,
    message: (m) =>
      `Intervalul de ridicare ales tocmai s-a completat. Te rugăm să alegi alt interval (cel mai apropiat disponibil începe la ${formatTime(m[1])}).`,
  },
  {
    match: /too crowded|PickupWindowCrowded/i,
    message: () => "Intervalul de ridicare ales tocmai s-a completat. Te rugăm să alegi alt interval.",
  },
  {
    match: /Not enough stock for ingredient/i,
    message: () => "Nu mai sunt destule ingrediente pentru această comandă. Încearcă o cantitate mai mică sau alt fel.",
  },
  {
    match: /Can't cancel Order when status/i,
    message: () => "Comanda nu mai poate fi anulată: bucătăria a confirmat-o deja.",
  },
  {
    match: /Can't (confirm Order|mark Order as \w+) when status is (\w+)/i,
    message: () => "Comanda și-a schimbat între timp statusul. Am reîmprospătat lista.",
  },
  {
    match: /already exists \| MenuItem/i,
    message: () => "Felul acesta e deja în meniu.",
  },
  {
    match: /past date/i,
    message: () => "Nu poți crea un meniu pentru o zi care a trecut.",
  },
  {
    match: /Suggestion date must be between (\S+) and (\S+)/i,
    message: (m) => `Sugestia se poate cere doar pentru zilele dintre ${m[1]} și ${m[2]}.`,
  },
  {
    match: /Suggestion size must be between (\d+) and (\d+)/i,
    message: (m) => `Numărul de feluri trebuie să fie între ${m[1]} și ${m[2]}.`,
  },
  {
    match: /Forecast horizon must be between (\d+) and (\d+)/i,
    message: (m) => `Prognoza se poate cere pentru ${m[1]}–${m[2]} zile.`,
  },
  {
    match: /negative value/i,
    message: () => "Cantitatea nu poate fi negativă.",
  },
  {
    match: /Student\.PhoneNumber to a blank/i,
    message: () => "Scrie numărul de telefon.",
  },
  {
    match: /Student\.(FirstName|LastName) to a blank/i,
    message: () => "Contul nu are nume și prenume. Completează-le în contul Keycloak și încearcă din nou.",
  },
  {
    match: /Not enough loyalty points/i,
    message: () => "Nu ai destule puncte de fidelitate pentru această recompensă.",
  },
  {
    match: /reward does not exist|InvalidRewardCode/i,
    message: () => "Recompensa aleasă nu mai este disponibilă. Reîmprospătează pagina.",
  },
  {
    match: /conflicted with a concurrent write|ConcurrencyConflict/i,
    message: () => "Punctele tocmai s-au modificat în altă parte. Reîmprospătează pagina și încearcă din nou.",
  },
  { match: /no student profile/i, message: () => "Completează-ți întâi profilul de student." },
  { match: /already been claimed by another student/i, message: () => "Altcineva a rezervat-o deja." },
  { match: /offer is no longer available/i, message: () => "Oferta a expirat." },
  {
    match: /your own uncollected order/i,
    message: () => "Nu poți rezerva o ofertă făcută din propria comandă neridicată.",
  },
  { match: /Offer claim .* was already picked up/i, message: () => "Oferta a fost deja ridicată." },
  { match: /already has a student profile/i, message: () => "Profilul tău de student există deja." },
  { match: /MenuItem\.Name to a blank/i, message: () => "Scrie numele felului." },
  { match: /MenuItem\.Price to a negative/i, message: () => "Prețul nu poate fi negativ." },
  {
    match: /History length must be between (\d+) and (\d+)/i,
    message: (m) => `Istoricul se poate cere pentru ${m[1]}–${m[2]} zile.`,
  },
];

const NOT_FOUND_BY_CONTEXT: Record<ErrorContext, string> = {
  default: "Nu am găsit ce căutai. Poate a fost șters între timp.",
  studentLookup: "Nu există niciun student cu acest număr de telefon.",
  dailyMenu: "Meniul pentru această zi nu a fost publicat încă.",
  placeOrder: "Unul dintre feluri nu mai există în meniu. Reîncarcă pagina.",
  cancelOrder: "Comanda nu mai există.",
  statusChange: "Comanda nu mai există.",
};

export function errorMessage(error: unknown, context: ErrorContext = "default"): string {
  if (!(error instanceof ApiError)) {
    return "Ceva nu a mers. Încearcă din nou.";
  }
  if (error.status === 0) {
    return "Nu putem contacta serverul. Verifică dacă API-ul rulează și încearcă din nou.";
  }
  for (const rule of RULES) {
    const m = error.serverMessage.match(rule.match);
    if (m) return rule.message(m);
  }
  switch (error.status) {
    case 401:
      return "Sesiunea a expirat. Intră din nou în cont.";
    case 403:
      return "Contul tău nu are drepturi pentru această acțiune.";
    case 404:
      return NOT_FOUND_BY_CONTEXT[context];
    case 409:
      return "Există deja. Reîmprospătează pagina ca să vezi starea actuală.";
    case 400:
      return "Cererea nu a putut fi procesată. Verifică datele introduse.";
    default:
      return error.status >= 500
        ? "A apărut o problemă pe server. Încearcă din nou peste câteva secunde."
        : "Ceva nu a mers. Încearcă din nou.";
  }
}

const STUDENT_SUSPENDED = /StudentSuspendedDueToNoShows|temporarily suspended due to \d+ no-show/i;
const PICKUP_WINDOW_CROWDED = /Pickup window is too crowded|PickupWindowCrowded/i;
const LOYALTY_REDEEM = /Not enough loyalty points|reward does not exist|InvalidRewardCode|ConcurrencyConflict|conflicted with a concurrent write/i;

/** Backend-ul refuză comanda până când studentul confirmă că a văzut alergenii (acknowledgeAllergens). */
export function isAllergenConflict(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 400 || error.status === 409) && ALLERGEN_CONFLICT.test(error.serverMessage);
}

/** Backend-ul blochează comanda când studentul are cel puțin 3 abateri NoShow în ultimele 30 de zile. */
export function isStudentSuspendedError(error: unknown): boolean {
  return error instanceof ApiError && error.status === 400 && STUDENT_SUSPENDED.test(error.serverMessage);
}

/** Backend-ul respinge comanda când intervalul de ridicare ales a atins capacitatea maximă. */
export function isPickupWindowCrowdedError(error: unknown): boolean {
  return error instanceof ApiError && error.status === 400 && PICKUP_WINDOW_CROWDED.test(error.serverMessage);
}

/** Backend-ul a respins răscumpărarea punctelor (sold insuficient, cod invalid sau conflict de concurență). */
export function isLoyaltyRedeemError(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 400 || error.status === 409) && LOYALTY_REDEEM.test(error.serverMessage);
}

export function isNotFound(error: unknown): boolean {
  return error instanceof ApiError && error.status === 404;
}
