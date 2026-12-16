// Singura instanță Keycloak din aplicație. Adresa vine din .env (VITE_KEYCLOAK_URL),
// implicit http://localhost:8080, adică exact ce pornește `docker compose up` din rădăcina repo-ului.
import Keycloak from "keycloak-js";

export const KEYCLOAK_URL = import.meta.env.VITE_KEYCLOAK_URL ?? "http://localhost:8080";
export const KEYCLOAK_REALM = "campus-canteen";

export const keycloak = new Keycloak({
  url: KEYCLOAK_URL,
  realm: KEYCLOAK_REALM,
  clientId: "campus-canteen-api",
});

/** Rolurile din realm (keycloak/import/campus-canteen-realm.json). */
export const ROLE = {
  student: "student",
  kitchen: "kitchen-staff",
  admin: "admin",
} as const;
export type Role = (typeof ROLE)[keyof typeof ROLE];

export const ROLE_LABEL: Record<Role, string> = {
  [ROLE.student]: "Student",
  [ROLE.kitchen]: "Bucătar",
  [ROLE.admin]: "Administrator",
};

/** Cheia i18n pentru eticheta fiecărui rol (role.student / role.kitchen / role.admin). */
export const ROLE_LABEL_KEY: Record<Role, string> = {
  [ROLE.student]: "role.student",
  [ROLE.kitchen]: "role.kitchen",
  [ROLE.admin]: "role.admin",
};

/** Unde ajunge fiecare rol după login. */
export const ROLE_HOME: Record<Role, string> = {
  [ROLE.student]: "/student",
  [ROLE.kitchen]: "/bucatarie",
  [ROLE.admin]: "/admin",
};

/** Un cont poate avea mai multe roluri; zona principală e cea cu cele mai multe drepturi. */
export function primaryRole(roles: string[]): Role | null {
  if (roles.includes(ROLE.admin)) return ROLE.admin;
  if (roles.includes(ROLE.kitchen)) return ROLE.kitchen;
  if (roles.includes(ROLE.student)) return ROLE.student;
  return null;
}

let initPromise: Promise<boolean> | null = null;

/**
 * Pornește sesiunea o singură dată (React StrictMode montează de două ori în dezvoltare).
 * check-sso: dacă există deja o sesiune Keycloak (cookie HttpOnly pe serverul Keycloak), o reia
 * fără redirect; altfel utilizatorul rămâne nelogat. Token-urile stau doar în memorie.
 */
export function initKeycloak(): Promise<boolean> {
  initPromise ??= keycloak.init({
    onLoad: "check-sso",
    pkceMethod: "S256",
    checkLoginIframe: false,
    silentCheckSsoRedirectUri: `${window.location.origin}/silent-check-sso.html`,
  });
  return initPromise;
}
