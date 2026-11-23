// Capturi de ecran ale tuturor paginilor la 390 / 1024 / 1440 px.
// Nu modifică date: doar citește. Rulează cu API-ul și `npm run dev` pornite:
//   npm run screenshots            (salvează în web/screenshots/)
import { chromium } from "playwright";
import { mkdirSync } from "node:fs";

const URL = process.env.WEB_URL ?? "http://localhost:5173";
const OUT = "screenshots";
const PHONE = process.env.STUDENT_PHONE ?? "+1-555-788-6354";
const WIDTHS = [
  { name: "390-telefon", width: 390, height: 844 },
  { name: "1024-tableta", width: 1024, height: 768 },
  { name: "1440-desktop", width: 1440, height: 900 },
];
const pad = (n) => String(n).padStart(2, "0");
const d = new Date();
d.setDate(d.getDate() + 1);
const TOMORROW = `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const REPORT_DAY = process.env.REPORT_DAY ?? "2026-11-12";

mkdirSync(OUT, { recursive: true });

const json = async (path) => (await fetch(URL + "/api/v1" + path)).json();
const student = await json(`/student/phonenumber/${encodeURIComponent(PHONE)}`);
const orders = await json(`/student/orders?studentId=${student.id}`);
const latest = [...orders].sort((a, b) => +new Date(b.pickupWindow.start) - +new Date(a.pickupWindow.start))[0];

const PAGES = [
  { file: "01-student-identificare", path: "/student", loggedOut: true, wait: "#phone" },
  { file: "02-student-meniu", path: "/student", wait: ".dish, .state--empty", setup: async (p) => {
      if (await p.getByLabel("Mâine").isEnabled()) await p.getByLabel("Mâine").check();
      await p.locator(".dish").first().waitFor().catch(() => {});
      const plus = p.locator(".dish").first().getByRole("button", { name: /Adaugă o porție/ });
      if (await plus.count()) await plus.click();
    } },
  latest && { file: "03-student-comanda", path: `/student/comanda/${latest.id}`, wait: ".order-status" },
  { file: "04-student-comenzile-mele", path: "/student/comenzi", wait: ".order-row, .state--empty" },
  { file: "05-bucatarie-comenzi", path: "/bucatarie", wait: ".board", setup: async (p) => {
      await p.getByLabel("Ziua ridicării").fill(TOMORROW);
      await p.waitForTimeout(800);
    } },
  { file: "06-bucatarie-meniu", path: "/bucatarie/meniu", wait: ".split", setup: async (p) => {
      await p.locator(".panel--dashed .row, .panel--dashed .state--empty, .panel--dashed .state--error").first().waitFor({ timeout: 90000 });
    } },
  { file: "07-admin-raport", path: "/admin", wait: ".toolbar", setup: async (p) => {
      await p.getByLabel("Ziua").fill(REPORT_DAY);
      await p.locator(".figures, .state--empty").first().waitFor();
    } },
  { file: "08-admin-stoc-prognoza", path: "/admin/stoc", wait: "table", setup: async (p) => {
      await p.locator("svg.chart").waitFor({ timeout: 90000 });
      await p.locator(".shortage, .ok").first().waitFor({ timeout: 90000 });
    } },
].filter(Boolean);

const browser = await chromium.launch();
for (const vp of WIDTHS) {
  for (const pg of PAGES) {
    const context = await browser.newContext({
      viewport: { width: vp.width, height: vp.height },
      reducedMotion: "reduce",
    });
    if (!pg.loggedOut) {
      await context.addInitScript((id) => localStorage.setItem("cantina.studentId", id), student.id);
    }
    const page = await context.newPage();
    await page.goto(URL + pg.path);
    await page.locator(pg.wait).first().waitFor({ timeout: 30000 });
    if (pg.setup) await pg.setup(page);
    await page.evaluate(() => document.fonts.ready);
    // Verificare automată: nicio derulare orizontală a paginii.
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
    const file = `${OUT}/${vp.name}-${pg.file}.png`;
    await page.screenshot({ path: file, fullPage: true });
    console.log(`${file}${overflow > 0 ? `  ⚠ derulare orizontală ${overflow}px` : ""}`);
    await context.close();
  }
}
await browser.close();
