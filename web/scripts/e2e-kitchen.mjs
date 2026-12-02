// Flux student → bucătărie cap-coadă, prin interfață, pe API-ul real.
// Creează date reale în baza locală (o comandă pentru mâine, eventual un meniu).
import { chromium } from "playwright";

const URL = "http://localhost:5173";
const out = process.argv[2] ?? "screenshots/flow";
const pad = (n) => String(n).padStart(2, "0");
const d = new Date();
d.setDate(d.getDate() + 1);
const TOMORROW = `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;

const browser = await chromium.launch();
const errors = [];
const track = (p) => {
  p.on("pageerror", (e) => errors.push(String(e)));
  p.on("console", (m) => m.type() === "error" && !m.text().includes("404") && errors.push(m.text()));
};
const step = (s) => console.log("•", s);

// --- student plasează o comandă pentru mâine
const student = await browser.newPage({ viewport: { width: 390, height: 844 } });
track(student);
await student.goto(`${URL}/student`);
if (await student.getByLabel("Numărul tău de telefon").isVisible().catch(() => false)) {
  await student.getByLabel("Numărul tău de telefon").fill("+1-555-788-6354");
  await student.getByRole("button", { name: "Continuă" }).click();
}
await student.locator(".dish").first().waitFor();
await student.getByLabel("Mâine").check();
await student.locator(".dish").first().waitFor();
await student.locator(".dish").nth(2).getByRole("button", { name: /Adaugă o porție/ }).click();
await student.getByLabel("Când vii să ridici?").selectOption({ index: 8 });
await student.getByRole("button", { name: "Plasează comanda" }).click();
await student.waitForURL(/\/student\/comanda\//);
const code = "#" + student.url().split("/").pop().slice(-4).toUpperCase();
step(`student a plasat ${code}`);

// --- bucătăria
const kitchen = await browser.newPage({ viewport: { width: 1440, height: 900 } });
track(kitchen);
await kitchen.goto(`${URL}/bucatarie`);
await kitchen.getByLabel("Ziua ridicării").fill(TOMORROW);
const ticket = kitchen.locator(".ticket", { hasText: code });
await ticket.waitFor();
const col = async () => ticket.locator("xpath=ancestor::section[contains(@class,'column')]").locator(".column__title").innerText();
step(`bucătărie vede ${code} în: ${await col()}`);
await kitchen.screenshot({ path: `${out}/k1-board.png`, fullPage: true });

await ticket.getByRole("button", { name: "Confirmă" }).click();
await kitchen.locator(".notice--success").waitFor();
step(`după Confirmă: ${await col()} | ${await kitchen.locator(".notice").innerText()}`);

await student.reload();
await student.locator(".estimate").waitFor({ timeout: 15000 });
step(`student vede: ${(await student.locator(".order-status__now").innerText()).replace(/\n/g, " ")} | ${await student.locator(".estimate").innerText()}`);
await student.screenshot({ path: `${out}/s5-cooking.png`, fullPage: true });

await ticket.getByRole("button", { name: "Gata" }).click();
await kitchen.waitForTimeout(600);
step(`după Gata: ${await col()}`);
await kitchen.screenshot({ path: `${out}/k2-ready.png`, fullPage: true });

await student.reload();
await student.locator(".order-status__now").waitFor();
step(`student vede: ${(await student.locator(".order-status__now").innerText()).replace(/\n/g, " ")}`);

await ticket.getByRole("button", { name: "Ridicată", exact: true }).click();
await kitchen.waitForTimeout(600);
step(`după Ridicată: tichet vizibil=${await ticket.isVisible()} | ${await kitchen.locator(".board-footer__counts").innerText()}`);

step("expirate");
await kitchen.getByRole("button", { name: /comenzile cu fereastra expirată/ }).click();
await kitchen.locator(".notice").waitFor();
console.log("  ", await kitchen.locator(".notice").innerText());

// --- meniul zilei
step("meniul de mâine");
await kitchen.goto(`${URL}/bucatarie/meniu`);
await kitchen.locator(".split").waitFor();
await kitchen.locator(".panel--dashed .row, .panel--dashed .state").first().waitFor({ timeout: 30000 });
console.log("  meniu creat:", await kitchen.locator(".panel:not(.panel--dashed) .row").count(), "feluri");
console.log("  sugestii:", (await kitchen.locator(".panel--dashed .row").allInnerTexts()).map((t) => t.replace(/\n/g, " ")).join(" || "));
const addLinks = kitchen.locator(".panel--dashed").getByRole("button", { name: "Adaugă în meniu" });
const before = await addLinks.count();
if (before > 0) {
  await addLinks.first().click();
  await kitchen.locator(".notice--success").waitFor();
  console.log("  ", await kitchen.locator(".notice").innerText());
}
console.log("  meniu creat acum:", await kitchen.locator(".panel:not(.panel--dashed) .row").count(), "feluri");
await kitchen.screenshot({ path: `${out}/k3-menu.png`, fullPage: true });

step("zi fără meniu → Creează meniul → adaug din catalog → scot");
const far = new Date();
far.setDate(far.getDate() + 10);
const FAR = `${far.getFullYear()}-${pad(far.getMonth() + 1)}-${pad(far.getDate())}`;
await kitchen.getByLabel("Ziua", { exact: true }).fill(FAR);
await kitchen.getByRole("button", { name: "Creează meniul" }).waitFor();
await kitchen.screenshot({ path: `${out}/k4-menu-empty.png`, fullPage: true });
await kitchen.getByRole("button", { name: "Creează meniul" }).click();
await kitchen.getByLabel("Adaugă din catalog").waitFor();
console.log("  ", await kitchen.locator(".notice").innerText());
await kitchen.getByLabel("Adaugă din catalog").selectOption({ index: 1 });
await kitchen.getByRole("button", { name: "Adaugă", exact: true }).click();
await kitchen.locator(".panel:not(.panel--dashed) .row").first().waitFor();
console.log("  ", await kitchen.locator(".notice").innerText());
await kitchen.locator(".panel:not(.panel--dashed) .row").first().getByRole("button", { name: "Scoate" }).click();
await kitchen.waitForTimeout(500);
console.log("  ", await kitchen.locator(".notice").innerText());
console.log("FAR", FAR);

step("zi trecută: sugestie indisponibilă");
await kitchen.getByLabel("Ziua", { exact: true }).fill(new Date().toISOString().slice(0, 10));
await kitchen.waitForTimeout(500);
console.log("  ", (await kitchen.locator(".panel--dashed .state").innerText()).replace(/\n/g, " "));

console.log("erori consolă:", errors.length ? errors : "niciuna");
await browser.close();
