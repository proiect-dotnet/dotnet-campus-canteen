// Ajutoare comune pentru scripturile Playwright: login real prin pagina Keycloak.
export const WEB = process.env.WEB_URL ?? "http://localhost:5173";
export const KEYCLOAK = process.env.KEYCLOAK_URL ?? "http://localhost:8080";
export const REALM = "campus-canteen";

/** Conturile de dezvoltare din keycloak/import/campus-canteen-realm.json. */
export const ACCOUNTS = {
  student: { user: "student1", pass: "student1" },
  kitchen: { user: "kitchen1", pass: "kitchen1" },
  admin: { user: "admin1", pass: "admin123" },
};

/** Completează formularul Keycloak și așteaptă întoarcerea în aplicație. */
export async function submitKeycloakLogin(page, user, pass) {
  await page.locator("#username").waitFor();
  await page.fill("#username", user);
  await page.fill("#password", pass);
  await page.click("#kc-login");
}

/** Intră în cont pornind de la `path` (implicit /intra) și așteaptă să ajungă înapoi în aplicație. */
export async function login(page, { user, pass }, path = "/intra") {
  await page.goto(WEB + path);
  if (!page.url().includes("/realms/")) {
    await page.getByRole("button", { name: "Intră în cont" }).click();
  }
  await submitKeycloakLogin(page, user, pass);
  await page.waitForURL((u) => u.href.startsWith(WEB) && !u.pathname.startsWith("/intra"), { timeout: 20000 });
}

/** Token de acces direct de la Keycloak (pentru verificări 401/403 pe API, fără browser). */
export async function tokenFor({ user, pass }) {
  const res = await fetch(`${KEYCLOAK}/realms/${REALM}/protocol/openid-connect/token`, {
    method: "POST",
    headers: { "Content-Type": "application/x-www-form-urlencoded" },
    body: new URLSearchParams({ grant_type: "password", client_id: "campus-canteen-api", username: user, password: pass }),
  });
  const body = await res.json();
  if (!body.access_token) throw new Error(`Nu am primit token pentru ${user}: ${JSON.stringify(body)}`);
  return body.access_token;
}

export function tomorrowIso() {
  const d = new Date();
  d.setDate(d.getDate() + 1);
  const pad = (n) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

export function collectErrors(page, into) {
  page.on("pageerror", (e) => into.push(`[${page.url()}] ${e}`));
  page.on("console", (m) => {
    // Răspunsurile 4xx așteptate (alergeni, 403 de test) apar ca „Failed to load resource"; le ignorăm.
    if (m.type() === "error" && !m.text().startsWith("Failed to load resource")) into.push(`[${page.url()}] ${m.text()}`);
  });
}
