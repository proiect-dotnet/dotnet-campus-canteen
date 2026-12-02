// Flux student cap-coadă, prin interfață, pe API-ul real.
import { chromium } from "playwright";

const URL = "http://localhost:5173";
const out = process.argv[2];
const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 390, height: 844 } });
const errors = [];
page.on("console", (m) => m.type() === "error" && errors.push(m.text()));
page.on("pageerror", (e) => errors.push(String(e)));

const step = (s) => console.log("•", s);

await page.goto(`${URL}/student`);
await page.screenshot({ path: `${out}/s0-identify.png`, fullPage: true });

step("telefon greșit → mesaj");
await page.getByLabel("Numărul tău de telefon").fill("+40-000");
await page.getByRole("button", { name: "Continuă" }).click();
console.log("  ", await page.getByRole("alert").innerText());

step("telefon corect");
await page.getByLabel("Numărul tău de telefon").fill("+1-555-788-6354");
await page.getByRole("button", { name: "Continuă" }).click();
await page.getByRole("heading", { level: 1 }).waitFor();
console.log("  h1:", await page.getByRole("heading", { level: 1 }).innerText());
await page.locator(".dish").first().waitFor();
console.log("  feluri:", await page.locator(".dish").count());
await page.screenshot({ path: `${out}/s1-menu.png`, fullPage: true });

step("aleg 2 porții din primul fel, 1 porție din al doilea");
await page.locator(".dish").nth(0).getByRole("button", { name: /Adaugă o porție/ }).click();
await page.locator(".dish").nth(0).getByRole("button", { name: /Adaugă o porție/ }).click();


await page.locator(".dish").nth(1).getByRole("button", { name: /Adaugă o porție/ }).click();
await page.screenshot({ path: `${out}/s2-chosen.png`, fullPage: true });

step("plasez fără interval → mesaj");
await page.getByRole("button", { name: "Plasează comanda" }).click();
console.log("  ", await page.locator(".notice--error").innerText());

step("aleg interval și plasez");
await page.getByLabel("Când vii să ridici?").selectOption({ index: 5 });
await page.getByRole("button", { name: "Plasează comanda" }).click();
await page.waitForURL(/\/student\/comanda\//);
await page.locator(".order-status").waitFor();
console.log("  url:", page.url());
console.log("  status:", await page.locator(".order-status__now").innerText());
console.log("  receipt:", (await page.locator(".receipt").innerText()).replace(/\n/g, " | "));
await page.screenshot({ path: `${out}/s3-order.png`, fullPage: true });
const orderId = page.url().split("/").pop();

step("anulez");
await page.getByRole("button", { name: "Anulează comanda" }).click();
await page.getByRole("button", { name: "Da, anulează" }).click();
await page.locator(".notice--success").waitFor();
await page.waitForTimeout(500);
console.log("  status:", await page.locator(".order-status__now").innerText());

step("comenzile mele");
await page.getByRole("link", { name: "Comenzile mele" }).first().click();
await page.locator(".order-row").first().waitFor();
console.log("  rânduri:", await page.locator(".order-row").count());
console.log("  primul:", (await page.locator(".order-row").first().innerText()).replace(/\n/g, " | "));
await page.screenshot({ path: `${out}/s4-orders.png`, fullPage: true });

console.log("orderId", orderId);
console.log("erori consolă:", errors.length ? errors : "niciuna");
await browser.close();
