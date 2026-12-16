// Încărcarea Stripe.js, o singură dată, din cheia publicabilă din env (VITE_STRIPE_PUBLISHABLE_KEY).
// Cheia NU e niciodată scrisă în cod: vine din mediu la build/dev. Fără ea, calea de plată cu
// client secret real afișează un mesaj clar, iar numerarul + simularea (provider Fake) merg oricum.
import { loadStripe, type Stripe } from "@stripe/stripe-js";

/** Cheia publicabilă Stripe din mediu (poate lipsi; atunci plata reală cu cardul nu e disponibilă). */
export const STRIPE_PUBLISHABLE_KEY: string | undefined = import.meta.env.VITE_STRIPE_PUBLISHABLE_KEY;

let stripePromise: Promise<Stripe | null> | null = null;

/**
 * Promisiunea Stripe, memoizată (loadStripe se cheamă o singură dată pe pagină). Întoarce null
 * dacă nu există cheie publicabilă, ca apelantul să poată afișa un mesaj în loc să se blocheze.
 */
export function getStripe(): Promise<Stripe | null> | null {
  if (!STRIPE_PUBLISHABLE_KEY) return null;
  if (!stripePromise) stripePromise = loadStripe(STRIPE_PUBLISHABLE_KEY);
  return stripePromise;
}
