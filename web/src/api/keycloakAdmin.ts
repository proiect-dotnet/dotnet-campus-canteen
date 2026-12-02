// Conturile de bucătar se gestionează direct în Keycloak, prin API-ul lui de administrare,
// cu token-ul administratorului logat (contul admin1 are rolurile realm-management
// view-users, query-users, manage-users și view-realm). API-ul nostru .NET nu ține parole sau secrete.
import { keycloak, KEYCLOAK_REALM, KEYCLOAK_URL, ROLE } from "../auth/keycloak";
import { ApiError } from "./client";

const ADMIN = `${KEYCLOAK_URL}/admin/realms/${KEYCLOAK_REALM}`;
const DEFAULT_ROLE = `default-roles-${KEYCLOAK_REALM}`;

export interface Cook {
  id: string;
  username: string;
  firstName?: string;
  lastName?: string;
  email?: string;
  enabled: boolean;
}

export interface NewCook {
  username: string;
  firstName: string;
  lastName: string;
  email: string;
  temporaryPassword: string;
}

async function call<T>(method: string, path: string, body?: unknown): Promise<{ data: T; location: string | null }> {
  await keycloak.updateToken(30);
  let res: Response;
  try {
    res = await fetch(ADMIN + path, {
      method,
      headers: { Authorization: `Bearer ${keycloak.token}`, ...(body === undefined ? {} : { "Content-Type": "application/json" }) },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new ApiError(0, "Keycloak unreachable");
  }
  const text = await res.text();
  if (!res.ok) {
    let message = text;
    try {
      const parsed = JSON.parse(text) as { errorMessage?: string; error?: string };
      message = parsed.errorMessage ?? parsed.error ?? text;
    } catch {
      /* corp text */
    }
    throw new ApiError(res.status, message);
  }
  return { data: (text ? JSON.parse(text) : undefined) as T, location: res.headers.get("Location") };
}

export const cooksApi = {
  list: async () => (await call<Cook[]>("GET", `/roles/${ROLE.kitchen}/users?max=200`)).data,

  /**
   * 1) creează contul cu parolă temporară (Keycloak cere schimbarea ei la primul login);
   * 2) adaugă rolul kitchen-staff;
   * 3) scoate rolul implicit (care dă „student" oricărui cont nou), ca bucătarul să nu fie și student.
   */
  create: async (c: NewCook) => {
    const created = await call<void>("POST", `/users`, {
      username: c.username,
      firstName: c.firstName,
      lastName: c.lastName,
      email: c.email,
      enabled: true,
      emailVerified: true,
      credentials: [{ type: "password", value: c.temporaryPassword, temporary: true }],
    });
    const id = created.location?.split("/").pop();
    if (!id) throw new ApiError(500, "Missing user id");
    const kitchenRole = (await call<object>("GET", `/roles/${ROLE.kitchen}`)).data;
    const defaultRole = (await call<object>("GET", `/roles/${DEFAULT_ROLE}`)).data;
    await call<void>("POST", `/users/${id}/role-mappings/realm`, [kitchenRole]);
    await call<void>("DELETE", `/users/${id}/role-mappings/realm`, [defaultRole]);
    return id;
  },
};

/** Mesaje în română pentru erorile Keycloak la crearea unui cont. */
export function cookErrorMessage(error: unknown): string {
  if (!(error instanceof ApiError)) return "Ceva nu a mers. Încearcă din nou.";
  if (error.status === 0) return "Serverul de autentificare (Keycloak) nu răspunde.";
  if (error.status === 403) return "Contul tău nu are drept să creeze conturi în Keycloak.";
  if (error.status === 409) {
    return /email/i.test(error.serverMessage) ? "Există deja un cont cu acest email." : "Există deja un cont cu acest nume de utilizator.";
  }
  if (/password/i.test(error.serverMessage)) return "Parola nu respectă regulile: minimum 8 caractere, dintre care cel puțin o cifră.";
  if (error.status === 400) return "Datele nu au fost acceptate. Verifică numele de utilizator, emailul și parola.";
  return "Contul nu a putut fi creat. Încearcă din nou.";
}
