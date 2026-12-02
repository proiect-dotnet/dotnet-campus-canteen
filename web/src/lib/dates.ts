// Date și ore. API-ul primește ferestrele de ridicare în ora locală, fără fus orar
// ("2026-11-24T12:00:00"); regula de 10:00 din backend compară tot cu ora locală.
// Unele comenzi din datele inițiale vin cu "Z" (UTC); new Date() le convertește corect.

const pad = (n: number) => String(n).padStart(2, "0");

/** yyyy-MM-dd în ora locală */
export function isoDate(d: Date): string {
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

export function addDays(d: Date, days: number): Date {
  const copy = new Date(d);
  copy.setDate(copy.getDate() + days);
  return copy;
}

export const today = () => isoDate(new Date());
export const tomorrow = () => isoDate(addDays(new Date(), 1));

/** Ora limită din CreateOrderHandler.OrderCutoff */
export const ORDER_CUTOFF_HOUR = 10;

export function isBeforeCutoff(now = new Date()): boolean {
  return now.getHours() < ORDER_CUTOFF_HOUR;
}

/** Ora locală, fără fus orar, în formatul acceptat de API. */
export function localDateTime(date: string, minutesFromMidnight: number): string {
  const h = Math.floor(minutesFromMidnight / 60);
  const m = minutesFromMidnight % 60;
  return `${date}T${pad(h)}:${pad(m)}:00`;
}

export function formatTime(value: string | null | undefined): string {
  if (!value) return "";
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return value;
  return `${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

const dayFormat = new Intl.DateTimeFormat("ro-RO", { weekday: "long", day: "numeric", month: "long" });
const shortDayFormat = new Intl.DateTimeFormat("ro-RO", { weekday: "short", day: "numeric", month: "short" });

/** „azi", „mâine" sau „marți, 24 noiembrie" */
export function friendlyDay(date: string): string {
  if (date === today()) return "azi";
  if (date === tomorrow()) return "mâine";
  return dayFormat.format(new Date(`${date}T00:00:00`));
}

export function shortDay(date: string): string {
  return shortDayFormat.format(new Date(`${date}T00:00:00`));
}

export function localDateOf(value: string): string {
  return isoDate(new Date(value));
}

/** Sloturile de 15 minute oferite studentului: 11:00–15:00 (decizie de interfață, nu regulă din backend). */
export const SLOT_FIRST_MINUTE = 11 * 60;
export const SLOT_LAST_START_MINUTE = 14 * 60 + 45;
export const SLOT_LENGTH = 15;

export function pickupSlots(date: string, now = new Date()): number[] {
  const slots: number[] = [];
  const isToday = date === isoDate(now);
  const nowMinutes = now.getHours() * 60 + now.getMinutes();
  for (let m = SLOT_FIRST_MINUTE; m <= SLOT_LAST_START_MINUTE; m += SLOT_LENGTH) {
    if (!isToday || m > nowMinutes) slots.push(m);
  }
  return slots;
}

export function slotLabel(minutes: number): string {
  const end = minutes + SLOT_LENGTH;
  return `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}–${pad(Math.floor(end / 60))}:${pad(end % 60)}`;
}

/** Câmpul de dată trimite valori parțiale în timpul tastării (ex. „0012-12-10"); le ignorăm. */
export function isCompleteDate(value: string): boolean {
  return /^\d{4}-\d{2}-\d{2}$/.test(value) && Number(value.slice(0, 4)) >= 2000;
}
