// Flux cap-coadă prin interfață, pe API-ul și Keycloak-ul reale.
// Rulează cu API-ul, Keycloak și `npm run dev` pornite:
//   node scripts/e2e.mjs [folder-capturi]
// ATENȚIE: creează date (un cont de student, un bucătar, o comandă) în Keycloak și în baza locală.
import { chromium } from "playwright";
import { mkdirSync } from "node:fs";
import { ACCOUNTS, WEB, collectErrors, login, submitKeycloakLogin, tokenFor, tomorrowIso } from "./lib.mjs";

const OUT = process.argv[2] ?? "screenshots/e2e";
mkdirSync(OUT, { recursive: true });
const TOMORROW = tomorrowIso();
const stamp = Date.now().toString().slice(-6);
const errors = [];
const results = [];
const step = (name, detail = "") => {
  results.push(name);
  console.log(`✓ ${name}${detail ? `: ${detail}` : ""}`);
};
const expect = (cond, msg) => {
  if (!cond) throw new Error(`Verificare eșuată: ${msg}`);
};

const browser = await chromium.launch();

// ---------- 1. Cont nou de student (înregistrare publică) ----------
const studentCtx = await browser.newContext({ viewport: { width: 390, height: 844 } });
const s = await studentCtx.newPage();
collectErrors(s, errors);
const newStudent = { user: `stud${stamp}`, pass: `Student${stamp}` };
await s.goto(`${WEB}/intra`);
await s.getByRole("button", { name: "Creează cont de student" }).click();
await s.locator("#kc-register-form").waitFor();
await s.fill("#username", newStudent.user);
await s.fill("#email", `${newStudent.user}@example.com`);
await s.fill("#firstName", "Ana");
await s.fill("#lastName", "Test");
await s.fill("#password", newStudent.pass);
await s.fill("#password-confirm", newStudent.pass);
await s.locator("#kc-register-form [type=submit]").click();
await s.getByRole("heading", { name: /Bun venit/ }).waitFor({ timeout: 20000 });
step("înregistrare student", `${newStudent.user} → completare profil`);

const tokenNew = await tokenFor(newStudent);
const roles = JSON.parse(Buffer.from(tokenNew.split(".")[1], "base64url").toString()).realm_access.roles;
expect(roles.includes("student") && !roles.includes("admin") && !roles.includes("kitchen-staff"), `roluri cont nou: ${roles}`);
step("contul nou are doar rolul student", roles.join(","));

await s.getByRole("button", { name: "Salvează și vezi meniul" }).click();
expect(await s.locator(".field__error").first().isVisible(), "validarea telefonului apare");
await s.getByLabel("Telefon").fill(`0722 ${stamp}`);
await s.getByLabel("Lactate").check();
await s.screenshot({ path: `${OUT}/01-student-profil.png`, fullPage: true });
await s.getByRole("button", { name: "Salvează și vezi meniul" }).click();
await s.getByRole("heading", { name: /Meniul de/ }).waitFor();
step("profil student creat (telefon + alergie)");

// ---------- 2. Comandă cu avertisment de alergeni ----------
await s.getByLabel("Mâine").check();
await s.locator(".dish").first().waitFor();
const mine = s.locator(".dish", { has: s.locator(".dish__allergen--mine") });
expect((await mine.count()) > 0, "există un fel cu alergia studentului");
await mine.first().getByRole("button", { name: /Adaugă o porție/ }).click();
await s.getByLabel("Când vii să ridici?").selectOption({ index: 6 });
await s.getByRole("button", { name: "Plasează comanda" }).click();
await s.locator(".notice--error").waitFor();
step("avertisment alergeni", (await s.locator(".notice--error").innerText()).replace(/\s+/g, " ").slice(0, 90));
await s.getByRole("button", { name: "Confirm și plasez comanda" }).click();
await s.waitForURL(/\/student\/comanda\//);
const orderId = s.url().split("/").pop();
const code = `#${orderId.slice(-4).toUpperCase()}`;
await s.locator(".order-status__now").waitFor();
step("comandă plasată", `${code}, ${await s.locator(".order-status__now").innerText()}`);
await s.screenshot({ path: `${OUT}/02-student-comanda-plasata.png`, fullPage: true });

// ---------- 3. Acces interzis și 401/403 ----------
await s.goto(`${WEB}/admin`);
await s.getByRole("heading", { name: "Nu ai acces aici" }).waitFor();
step("student pe /admin → pagina „Nu ai acces aici”");
await s.screenshot({ path: `${OUT}/03-student-fara-acces.png`, fullPage: true });

const api = (path, token) => fetch(`${WEB}/api/v2${path}`, { headers: token ? { Authorization: `Bearer ${token}` } : {} });
expect((await api("/me")).status === 401, "fără token → 401");
step("API fără token", "GET /api/v2/me → 401");expect((await api("/admin/reports/daily", tokenNew)).status === 403, "student pe raport → 403");
step("API cu rol greșit", "student → GET /api/v2/admin/reports/daily → 403");
expect((await api("/kitchen/orders", tokenNew)).status === 403, "student pe comenzi bucătărie → 403");
step("API cu rol greșit", "student → GET /api/v2/kitchen/orders → 403");
expect((await api(`/me/orders/${orderId}`, await tokenFor(ACCOUNTS.student))).status === 404, "alt student nu vede comanda");
step("alt student nu vede comanda", "student1 → GET /api/v2/me/orders/{id} → 404");

// Rata de schimb EUR→RON e publică (fără token) și expune sursa (Live/Fallback).
const rateRes = await fetch(`${WEB}/api/v1/exchange-rate`);
const rate = await rateRes.json();
expect(rateRes.status === 200 && rate.base === "EUR" && rate.quote === "RON" && typeof rate.ronPerEur === "number", `răspuns exchange-rate: ${JSON.stringify(rate)}`);
expect(rate.source === "Live" || rate.source === "Fallback", `sursa ratei: ${rate.source}`);
step("rata de schimb (public)", `1 EUR = ${rate.ronPerEur} RON, sursă ${rate.source}`);

// Comanda plasată mai sus (numerar, implicit) e Plasată și poartă metoda de plată numeric.
const myOrderRes = await api(`/me/orders/${orderId}`, tokenNew);
const myOrder = await myOrderRes.json();
expect(myOrderRes.status === 200 && myOrder.paymentMethod === 0, `comandă numerar: status ${myOrderRes.status}, paymentMethod ${myOrder.paymentMethod}`);
step("comanda numerar prin /me/orders", `paymentMethod=${myOrder.paymentMethod} (Cash), status ${myOrder.status}`);

// ---------- 4. Bucătăria mută comanda pe statusuri ----------
const kitchenCtx = await browser.newContext({ viewport: { width: 1280, height: 900 } });
const k = await kitchenCtx.newPage();
collectErrors(k, errors);
await login(k, ACCOUNTS.kitchen);
expect(k.url().endsWith("/bucatarie"), `bucătarul ajunge în zona lui (${k.url()})`);
await k.getByLabel("Ziua ridicării").fill(TOMORROW);
const ticket = k.locator(".ticket", { hasText: code });
await ticket.waitFor();
const col = () => ticket.locator("xpath=ancestor::section[contains(@class,'column')]").locator(".column__title").innerText();
step("bucătăria vede comanda", await col());
await ticket.getByRole("button", { name: "Confirmă" }).click();
await k.locator(".notice--success").waitFor();
step("Confirmă", await col());

await s.goto(`${WEB}/student/comanda/${orderId}`);
await s.locator(".ready__sentence").waitFor({ timeout: 15000 });
step("student vede estimarea ML", (await s.locator(".ready__sentence").innerText()).replace(/\s+/g, " "));
await s.screenshot({ path: `${OUT}/04-student-estimare.png`, fullPage: true });

await ticket.getByRole("button", { name: "Gata" }).click();
await k.waitForTimeout(800);
step("Gata", await col());
await k.screenshot({ path: `${OUT}/05-bucatarie-tablou.png`, fullPage: true });
await s.reload();
await s.locator(".order-status__now").waitFor();
await s.waitForTimeout(400);
step("student vede statusul nou", (await s.locator(".order-status__now").innerText()).replace(/\s+/g, " "));

await ticket.getByRole("button", { name: "Ridicată", exact: true }).click();
await k.waitForTimeout(800);
await s.reload();
await s.locator(".order-status__now").waitFor();
await s.waitForTimeout(400);
step("după Ridicată, studentul vede", (await s.locator(".order-status__now").innerText()).replace(/\s+/g, " "));
await s.screenshot({ path: `${OUT}/06-student-ridicata.png`, fullPage: true });

// ---------- 5. Sugestia de meniu ----------
await k.goto(`${WEB}/bucatarie/meniu`);
await k.locator(".glance__day").first().waitFor({ timeout: 30000 });
await k.locator(".panel--dashed .bars__row, .panel--dashed .state").first().waitFor({ timeout: 30000 });
step("sugestie de meniu", `${await k.locator(".panel--dashed .bars__row").count()} feluri sugerate; ${await k.locator(".glance__day").count()} zile în „Ce se estimează”`);
await k.screenshot({ path: `${OUT}/07-bucatarie-meniu-sugestie.png`, fullPage: true });

// ---------- 5b. Feedback pe feluri și alerte de stoc (funcțiile noi) ----------
for (const path of ["/kitchen/feedback/menuitems", "/kitchen/stock-alerts", "/kitchen/shopping-list", "/kitchen/shopping-list/csv"]) {
  expect((await api(path, tokenNew)).status === 403, `student pe ${path} → 403`);
}
step("student pe rutele noi de bucătărie", "feedback/menuitems, stock-alerts, shopping-list(/csv) → 403");
const ratingsRes = await api("/kitchen/feedback/menuitems", await tokenFor(ACCOUNTS.kitchen));
const ratingsBody = await ratingsRes.json();
expect(ratingsRes.status === 200 && !JSON.stringify(ratingsBody).includes(newStudent.user), "agregarea nu conține date de student");
step("agregare feedback pe feluri", `${ratingsBody.totalRatings} evaluări, prag ${ratingsBody.minRatings}`);

await k.goto(`${WEB}/bucatarie/feedback`);
await k.locator(".chart-card, .state--empty").first().waitFor({ timeout: 30000 });
step("pagina „Feedback pe feluri”", (await k.locator(".chart-card__title, .state__title").first().innerText()).replace(/\s+/g, " "));
await k.screenshot({ path: `${OUT}/07b-bucatarie-feedback.png`, fullPage: true });

await k.goto(`${WEB}/bucatarie/stoc`);
await k.locator(".needs__row, .chart-card").first().waitFor({ timeout: 60000 });
await k.locator(".live-pill--connected").waitFor({ timeout: 20000 });
step("pagina „Stoc live”, conectată la /hubs/stock", (await k.locator(".chart-card__title").first().innerText()).replace(/\s+/g, " "));
await k.screenshot({ path: `${OUT}/07c-bucatarie-stoc-live.png`, fullPage: true });

await k.goto(`${WEB}/bucatarie/cumparaturi`);
await k.locator(".table, .state--empty").first().waitFor({ timeout: 60000 });
const [csv] = await Promise.all([k.waitForEvent("download"), k.getByRole("button", { name: "Descarcă CSV" }).click()]);
expect(csv.suggestedFilename().startsWith("lista-cumparaturi-"), `nume fișier CSV: ${csv.suggestedFilename()}`);
step("listă de cumpărături + CSV", csv.suggestedFilename());
await k.screenshot({ path: `${OUT}/07d-bucatarie-cumparaturi.png`, fullPage: true });

// ---------- 6. Admin: pagina dorită se păstrează după login ----------
const adminCtx = await browser.newContext({ viewport: { width: 1440, height: 900 } });
const a = await adminCtx.newPage();
collectErrors(a, errors);
await a.goto(`${WEB}/admin/stoc`);
await a.waitForURL(/\/intra\?inapoi=/);
await a.getByRole("button", { name: "Intră în cont" }).click();
await submitKeycloakLogin(a, ACCOUNTS.admin.user, ACCOUNTS.admin.pass);
await a.waitForURL(`${WEB}/admin/stoc`, { timeout: 20000 });
step("login păstrează pagina dorită", "/admin/stoc → /intra → Keycloak → /admin/stoc");

await a.goto(`${WEB}/admin`);
await a.getByLabel("Ziua").fill(TOMORROW);
await a.locator(".figures, .state--empty").first().waitFor();
step("raport zilnic", (await a.locator(".figures").innerText().catch(() => "gol")).replace(/\s+/g, " "));
await a.screenshot({ path: `${OUT}/08-admin-raport.png`, fullPage: true });

await a.goto(`${WEB}/admin/prognoza`);
await a.locator(".fchart__svg").waitFor({ timeout: 60000 });
await a.locator(".bars__row").first().waitFor({ timeout: 60000 });
await a.locator(".needs__row").first().waitFor({ timeout: 60000 });
const titles = await a.locator(".chart-card__title").allInnerTexts();
step("prognoză: titluri-concluzie", titles.join(" | "));
await a.locator(".fchart__plot").focus();
await a.keyboard.press("ArrowRight");
await a.keyboard.press("ArrowRight");
step("tooltip din tastatură", (await a.locator(".fchart__tooltip").innerText()).replace(/\s+/g, " "));
await a.screenshot({ path: `${OUT}/09-admin-prognoza.png`, fullPage: true });

// ---------- 7. Admin creează un bucătar, care se loghează și își schimbă parola ----------
await a.goto(`${WEB}/admin/bucatari`);
await a.locator(".rows .row").first().waitFor();
const cook = { user: `bucatar${stamp}`, temp: `Temp${stamp}1`, final: `Gatit${stamp}9` };
await a.getByLabel("Prenume").fill("Ion");
await a.getByLabel("Nume", { exact: true }).fill("Bucătaru");
await a.getByLabel("Nume de utilizator").fill(cook.user);
await a.getByLabel("Email").fill(`${cook.user}@example.com`);
await a.getByLabel("Parolă temporară").fill(cook.temp);
await a.getByRole("button", { name: "Creează contul" }).click();
await a.locator(".notice--success").waitFor({ timeout: 15000 });
step("admin creează bucătar", await a.locator(".notice--success").innerText());
await a.screenshot({ path: `${OUT}/10-admin-bucatari.png`, fullPage: true });

const cookCtx = await browser.newContext({ viewport: { width: 1024, height: 768 } });
const c = await cookCtx.newPage();
collectErrors(c, errors);
await c.goto(`${WEB}/intra`);
await c.getByRole("button", { name: "Intră în cont" }).click();
await submitKeycloakLogin(c, cook.user, cook.temp);
await c.locator("#password-new").waitFor();
await c.fill("#password-new", cook.final);
await c.fill("#password-confirm", cook.final);
await c.locator("[type=submit]").first().click();
await c.waitForURL(`${WEB}/bucatarie`, { timeout: 20000 });
const cookRoles = JSON.parse(Buffer.from((await tokenFor({ user: cook.user, pass: cook.final })).split(".")[1], "base64url").toString()).realm_access.roles;
expect(cookRoles.includes("kitchen-staff") && !cookRoles.includes("student"), `roluri bucătar nou: ${cookRoles}`);
step("bucătarul nou intră și ajunge la /bucatarie", `roluri: ${cookRoles.join(",")}`);

// ---------- 8. Ieșire din cont ----------
await c.getByRole("button", { name: "Ieși din cont" }).click();
await c.waitForURL(`${WEB}/intra`, { timeout: 20000 });
await c.goto(`${WEB}/bucatarie`);
await c.waitForURL(/\/intra\?inapoi=/);
step("după „Ieși din cont”, rutele protejate trimit la intrare");

console.log(`\n${results.length} verificări trecute.`);
console.log("Erori în consolă:", errors.length ? errors : "niciuna");
await browser.close();
