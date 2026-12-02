import { useEffect, useRef, useState } from "react";

/** Lățimea reală a unui element; graficele se redesenează când se schimbă (telefon ↔ desktop). */
export function useElementWidth<T extends HTMLElement>(fallback = 640) {
  const ref = useRef<T | null>(null);
  const [width, setWidth] = useState(fallback);
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const update = () => setWidth(Math.max(240, Math.round(el.getBoundingClientRect().width)));
    update();
    const observer = new ResizeObserver(update);
    observer.observe(el);
    return () => observer.disconnect();
  }, []);
  return [ref, width] as const;
}

/** Repere „rotunde" pe axa Y (1, 2, 5 × 10^k), cam `count` bucăți, pornind de la 0. */
export function niceTicks(max: number, count = 4): number[] {
  if (max <= 0) return [0, 1];
  const raw = max / count;
  const pow = 10 ** Math.floor(Math.log10(raw));
  const step = [1, 2, 5, 10].map((m) => m * pow).find((s) => s >= raw) ?? raw;
  const ticks: number[] = [];
  for (let v = 0; v <= max + step * 0.001; v += step) ticks.push(Math.round(v));
  if (ticks[ticks.length - 1] < max) ticks.push(ticks[ticks.length - 1] + step);
  return ticks;
}

const intFormat = new Intl.NumberFormat("ro-RO", { maximumFractionDigits: 0 });
/** Numere întregi, cu separator de mii românesc; fără zecimale false. */
export const fmt = (n: number) => intFormat.format(Math.round(n));

const dayMonth = new Intl.DateTimeFormat("ro-RO", { day: "numeric", month: "short" });
const weekdayShort = new Intl.DateTimeFormat("ro-RO", { weekday: "short" });
const fullDay = new Intl.DateTimeFormat("ro-RO", { weekday: "long", day: "numeric", month: "long" });

const asDate = (iso: string) => new Date(`${iso}T00:00:00`);
/** „3 dec." */
export const fmtDayMonth = (iso: string) => dayMonth.format(asDate(iso));
/** „mie." */
export const fmtWeekday = (iso: string) => weekdayShort.format(asDate(iso));
/** „miercuri, 3 decembrie" */
export const fmtFullDay = (iso: string) => fullDay.format(asDate(iso));
/** „miercuri" */
export const fmtWeekdayLong = (iso: string) => new Intl.DateTimeFormat("ro-RO", { weekday: "long" }).format(asDate(iso));
