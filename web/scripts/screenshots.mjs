// Capturi de ecran pentru fiecare zonă, la 390 / 1024 / 1440 px, cu login real prin Keycloak.
// Doar citește date (nu creează comenzi). Rulează cu API-ul, Keycloak și `npm run dev` pornite:
//   npm run screenshots              (salvează în web/screenshots/, ignorat de git)
// Variabile opționale: WEB_URL, KEYCLOAK_URL (implicit http://localhost:8080).
import { chromium } from "playwright";
import { mkdirSync } from "node:fs";
import { ACCOUNTS, WEB, login, tomorrowIso } from "./lib.mjs";

const OUT = process.argv[2] ?? "screenshots";
const WIDTHS = [
  { name: "390", width: 390, height: 844 },
  { name: "1024", width: 1024, height: 768 },
  { name: "1440", width: 1440, height: 900 },
];
const TOMORROW = tomorrowIso();

const AREAS = {
  anonymous: [{ file: "00-intrare", path: "/intra", wait: ".welcome__card" }],
  student: [
    { file: "10-student-meniu", path: "/student", wait: ".dish, .state--empty, .form" },
    { file: "11-student-comenzi", path: "/student/comenzi", wait: ".order-row, .state--empty, .form" },
    {
      file: "12-student-comanda",
      path: "/student/comenzi",
      wait: ".order-row, .state--empty",
      setup: async (p) => {
        const first = p.locator(".order-row").first();
        if (await first.count()) {
          await first.click();
          await p.locator(".order-status").waitFor();
        }
      },
    },
    { file: "13-student-fara-acces", path: "/admin", wait: ".center-page" },
  ],
  kitchen: [
    {
      file: "20-bucatarie-comenzi",
      path: "/bucatarie",
      wait: ".board",
      setup: async (p) => {
        await p.getByLabel("Ziua ridicării").fill(TOMORROW);
        await p.waitForTimeout(800);
      },
    },
    { file: "21-bucatarie-meniu", path: "/bucatarie/meniu", wait: ".panel--dashed .bars__row, .panel--dashed .state", settle: 1500 },
  ],
  admin: [
    {
      file: "30-admin-raport",
      path: "/admin",
      wait: ".figures, .state--empty",
      setup: async (p) => {
        await p.getByLabel("Ziua").fill(TOMORROW);
        await p.locator(".figures, .state--empty").first().waitFor();
      },
    },
    { file: "31-admin-prognoza", path: "/admin/prognoza", wait: ".needs__row", settle: 800 },
    { file: "32-admin-stoc", path: "/admin/stoc", wait: ".table" },
    { file: "33-admin-produse", path: "/admin/produse", wait: ".rows .row" },
    { file: "34-admin-bucatari", path: "/admin/bucatari", wait: ".rows .row, .state--empty" },
  ],
};

mkdirSync(OUT, { recursive: true });
const browser = await chromium.launch();
let count = 0;

for (const [area, pages] of Object.entries(AREAS)) {
  for (const w of WIDTHS) {
    const ctx = await browser.newContext({ viewport: { width: w.width, height: w.height } });
    const page = await ctx.newPage();
    if (area !== "anonymous") await login(page, ACCOUNTS[area]);
    for (const p of pages) {
      await page.goto(WEB + p.path);
      await page.locator(p.wait).first().waitFor({ timeout: 60000 });
      if (p.setup) await p.setup(page);
      await page.waitForTimeout(p.settle ?? 300);
      await page.screenshot({ path: `${OUT}/${p.file}-${w.name}.png`, fullPage: true });
      count++;
    }
    await ctx.close();
  }
}

console.log(`${count} capturi în ${OUT}/`);
await browser.close();
