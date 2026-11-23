// Admin cap-coadă: raport pe o zi cu date, modificare de stoc (readusă la valoarea inițială), prognoză.
import { chromium } from "playwright";

const URL = "http://localhost:5173";
const REPORT_DAY = process.argv[2] ?? "2026-11-12";
const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
const errors = [];
page.on("pageerror", (e) => errors.push(String(e)));
page.on("console", (m) => m.type() === "error" && errors.push(m.text()));
const step = (s) => console.log("•", s);

step(`raport ${REPORT_DAY}`);
await page.goto(`${URL}/admin`);
await page.getByLabel("Ziua").fill(REPORT_DAY);
await page.locator(".figures").waitFor();
console.log("  ", (await page.locator(".figures").innerText()).replace(/\n/g, " "));
console.log("   rânduri vânzări:", await page.locator("tbody tr").count());

step("raport zi fără comenzi");
await page.getByLabel("Ziua").fill("2026-12-25");
await page.locator(".state--empty").waitFor();
console.log("  ", (await page.locator(".state--empty").innerText()).replace(/\n/g, " "));

step("stoc: modific Roșii și revin");
await page.goto(`${URL}/admin/stoc`);
const row = page.locator("tr", { hasText: "Roșii" }).first();
await row.waitFor();
const original = (await row.locator("td").nth(1).innerText()).trim();
await row.getByRole("button", { name: /Modifică/ }).click();
await page.getByLabel(/Cantitate nouă pentru Roșii/).fill(String(Number(original) + 5));
await page.getByRole("button", { name: "Salvează" }).click();
await page.locator(".notice--success").waitFor();
console.log("  ", await page.locator(".notice").first().innerText());
console.log("   în tabel:", await row.locator("td").nth(1).innerText());

step("valoare negativă → mesaj (validare în interfață)");
await row.getByRole("button", { name: /Modifică/ }).click();
await page.getByLabel(/Cantitate nouă pentru Roșii/).fill("-3");
await page.getByRole("button", { name: "Salvează" }).click();
console.log("  ", await page.locator(".notice--error").innerText());

await page.getByLabel(/Cantitate nouă pentru Roșii/).fill(original);
await page.getByRole("button", { name: "Salvează" }).click();
await page.waitForTimeout(400);
console.log("   readus la:", await row.locator("td").nth(1).innerText(), "(inițial", original + ")");

step("prognoză");
await page.locator("svg.chart").waitFor({ timeout: 60000 });
console.log("   bare:", await page.locator("svg.chart rect.bar").count());
await page.locator("text=Necesar de ingrediente").waitFor();
await page.locator(".shortage, .ok").first().waitFor({ timeout: 60000 });
console.log("  ", await page.locator(".figures-note").last().innerText());
await page.getByLabel("Orizont").selectOption("14");
await page.waitForFunction(() => document.querySelectorAll("svg.chart rect.bar").length === 14, null, { timeout: 60000 });
console.log("   bare la 14 zile:", await page.locator("svg.chart rect.bar").count());

console.log("erori consolă:", errors.length ? errors : "niciuna");
await browser.close();
