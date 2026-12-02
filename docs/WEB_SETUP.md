# Interfața web: ce s-a făcut și cum funcționează

Documentul descrie interfața web din folderul `web/`: ce face, cum e construită, ce endpoint-uri folosește, ce decizii s-au luat și cum se verifică.
Pașii de instalare și pornire sunt în [`web/README.md`](../web/README.md).

## 1. Ce s-a făcut în această etapă

Până acum, API-ul se folosea doar din Swagger. În această etapă s-a adăugat o interfață web completă, într-un folder separat (`web/`), **fără nicio modificare în backend**.

- **Student:** identificare după telefon (sau profil nou), meniul zilei, plasarea comenzii cu interval de ridicare, pagina comenzii cu firul de status și estimarea de timp, anulare, lista comenzilor proprii.
- **Bucătărie:** tablou de comenzi pe coloane de status, cu acțiunea următoare pe fiecare comandă și reîmprospătare automată. Pagina „Meniul zilei" ține separat meniul creat (vizibil studenților) de sugestia calculată (care nu se salvează).
- **Admin:** raport zilnic, stoc curent cu modificare, grafic de comenzi prezise și tabel cu necesarul de ingrediente.
- **Stări complete pe fiecare ecran:** încărcare, listă goală cu text util, eroare cu „Încearcă din nou" și mesaj de succes după acțiuni.

### Stack-ul ales și de ce

| Alegere | De ce |
|---|---|
| **Vite + React + TypeScript** | Pornire rapidă, tipuri care oglindesc DTO-urile din backend, un singur `npm run dev`. |
| **CSS simplu cu variabile** (`src/styles.css`), fără bibliotecă de componente | Mai puține dependențe, aspect propriu, ușor de explicat. |
| **`react-router-dom`** | Câte o adresă pentru fiecare ecran (`/student`, `/bucatarie`, `/admin/stoc`…). |
| **Proxy în `vite.config.ts`** (`/api` → `http://localhost:5119`) | Browserul vede o singură origine, deci nu e nevoie de CORS și nu se modifică `Program.cs`. |
| **Graficul desenat direct în SVG** | E un singur grafic; o bibliotecă de grafice ar fi fost prea mult. |
| **Playwright** (doar dependență de dezvoltare) | Scripturi care parcurg fluxurile și fac capturi de ecran. Nu face parte din aplicație. |

Dependențe de rulare: `react`, `react-dom`, `react-router-dom`.
Dependențe de dezvoltare: `vite`, `@vitejs/plugin-react`, `typescript`, `@types/react`, `@types/react-dom`, `playwright`.
Versiunile exacte sunt în `web/package.json` și `web/package-lock.json`.

### Structura folderului `web/`

```
web/
├── index.html            pagina de pornire; încarcă fonturile și src/main.tsx
├── vite.config.ts        port 5173 și proxy /api → http://localhost:5119
├── tsconfig.json
├── package.json / package-lock.json
├── .gitignore            node_modules/, dist/, screenshots/, *.tsbuildinfo
├── README.md             pornire și probleme frecvente
├── scripts/              scripturi Playwright (capturi + fluxuri cap-coadă)
└── src/
    ├── main.tsx          punctul de intrare
    ├── App.tsx           rutele
    ├── styles.css        toate stilurile
    ├── api/
    │   ├── types.ts      tipurile DTO-urilor din backend
    │   ├── client.ts     SINGURUL loc care face cereri HTTP
    │   ├── labels.ts     SINGURUL loc cu etichete: statusuri, ingrediente, monedă
    │   └── errors.ts     SINGURUL loc care traduce erorile în mesaje
    ├── lib/              date și ore, încărcare cu stări (useAsync), studentul ales
    ├── components/       antetul cu roluri, insigne de status, stări (încărcare/gol/eroare)
    └── pages/
        ├── student/      Identify, StudentMenu, OrderPage, MyOrders
        ├── kitchen/      KitchenBoard, KitchenMenu
        └── admin/        DailyReport, StockForecast
```

### Endpoint-uri folosite

Toate sunt citite din codul backend (`Features/**/…Endpoint.cs`) și au fost apelate real din interfață.

| Ecran | Metodă | Rută |
|---|---|---|
| Student: identificare | GET | `/api/v1/student/phonenumber/{telefon}` |
| Student: profil nou (cu alergii) | POST | `/api/v1/student` |
| Student: restricție după neridicări | GET | `/api/v1/students/{id}/penalty-status` (atenție: `students`, la plural) |
| Student: date profil | GET | `/api/v1/student/{id}` |
| Student: meniu | GET | `/api/v1/student/dailymenus/date/{yyyy-MM-dd}` |
| Student: meniu (nume, prețuri) | GET | `/api/v1/student/menuitem` |
| Student: plasare comandă | POST | `/api/v1/student/orders` (cu `acknowledgeAllergens` după confirmare) |
| Student: comanda ta | GET | `/api/v1/student/orders/{id}` |
| Student: estimare de timp | GET | `/api/v1/student/orders/{id}/ready-time` |
| Student: anulare | POST | `/api/v1/student/orders/{id}/cancel` |
| Student: comenzile mele | GET | `/api/v1/student/orders?studentId={id}` |
| Bucătărie: tablou | GET | `/api/v1/kitchen/orders` |
| Bucătărie: nume feluri | GET | `/api/v1/kitchen/menuitem` |
| Bucătărie: Confirmă | POST | `/api/v1/kitchen/orders/{id}/confirm` |
| Bucătărie: Gata | POST | `/api/v1/kitchen/orders/{id}/ready` |
| Bucătărie: Ridicată | POST | `/api/v1/kitchen/orders/{id}/picked-up` |
| Bucătărie: Neridicată | POST | `/api/v1/kitchen/orders/{id}/no-show` |
| Bucătărie: marchează expirate | POST | `/api/v1/kitchen/orders/process-expired` |
| Meniul zilei: meniul creat | GET | `/api/v1/kitchen/dailymenus/date/{yyyy-MM-dd}` |
| Meniul zilei: creează | POST | `/api/v1/kitchen/dailymenus` |
| Meniul zilei: adaugă fel | POST | `/api/v1/kitchen/dailymenus/{id}/menuitems` |
| Meniul zilei: scoate fel | DELETE | `/api/v1/kitchen/dailymenus/{id}/menuitems/{menuItemId}` |
| Meniul zilei: sugestie | GET | `/api/v1/kitchen/dailymenus/suggestion?date=&size=` |
| Admin: raport | GET | `/api/v1/reports/daily?date=` |
| Admin: stoc | GET | `/api/v1/stocks` |
| Admin: modifică stoc | PUT | `/api/v1/stocks/{ingredient}` |
| Admin: prognoză comenzi | GET | `/api/v1/forecast/orders?days=` |
| Admin: necesar ingrediente | GET | `/api/v1/forecast/stock-needs?days=` |

### Statusurile comenzii (numere → etichete)

API-ul trimite statusul ca număr (`Domain/Orders/OrderStatus.cs`). Traducerea se face într-un singur loc, `web/src/api/labels.ts`.
Fiecare status are și un simbol, ca informația să nu depindă doar de culoare.

| Număr | În backend | În interfață | Simbol |
|---|---|---|---|
| 0 | Placed | Plasată | ○ |
| 1 | Cooking | Se gătește | ◔ |
| 6 | AlmostReady | Aproape gata | ◕ |
| 2 | Ready | Gata de ridicat | ● |
| 4 | PickedUp | Ridicată | ✓ |
| 5 | NoShow | Neridicată | ! |
| 3 | Cancelled | Anulată | × |

Tot în `labels.ts` se traduc alergenii (enum numeric `Domain/Allergens/Allergen.cs`: 0 Gluten, 1 Lactate, 2 Ouă …), ingredientele (enum numeric, cu excepția `forecast/stock-needs`, unde vin ca text), moneda (0 USD, 1 EUR, 2 RON) și motivele sugestiei de meniu.

### Erorile (400 / 404 / 409 → mesaje)

Backend-ul mapează erorile astfel: cod care se termină în `NotFound` → **404**, `AlreadyExists` sau `Duplicate…` → **409**, restul → **400** (`Features/Common/ErrorExtensions.cs`).
Corpul răspunsului e doar un text în engleză, fără cod de eroare. De aceea `web/src/api/errors.ts`:

1. **Recunoaște cazurile cunoscute după fragmente din text.** De exemplu, „Orders close at" devine „Comenzile pentru azi se închid la 10:00. Poți comanda pentru mâine.", iar „too crowded" devine „Intervalul ales e plin…" (cu ora intervalului liber, dacă API-ul o dă).
2. **Altfel, alege mesajul după codul HTTP:**
   - 404 → mesaj în funcție de context (ex. „Nu există niciun student cu acest număr de telefon.");
   - 409 → „Există deja…";
   - 400 → „Cererea nu a putut fi procesată…".
3. **Două cazuri speciale la plasarea comenzii:**
   - *conflict de alergeni* (400, „contains allergens matching student's allergies"): mesajul numește felul și alergenii, iar butonul devine „Confirm și plasez comanda"; al doilea click retrimite comanda cu `acknowledgeAllergens: true`. Decizia rămâne la backend;
   - *cont suspendat după neridicări* (400, „temporarily suspended"): apare data la care se termină restricția. Pagina citește și `penalty-status` la intrare, afișează restricția și dezactivează butonul de comandă.
4. **Când API-ul nu răspunde** (eroare de rețea, sau proxy-ul Vite întoarce 5xx fără corp), afișează „Nu putem contacta serverul. Verifică dacă API-ul rulează…".

Textul tehnic din backend nu se afișează niciodată utilizatorului.

## 2. Decizii de design

**Atmosfera:** cantină universitară caldă și curată, nu un dashboard generic.

**Paleta** (definită ca variabile CSS în `src/styles.css`). Contrastul e calculat pe fundalul `#FAF7F2`, conform WCAG AA:

| Rol | Cod | Contrast |
|---|---|---|
| Fundal | `#FAF7F2` | — |
| Suprafețe | `#FFFCF7` | — |
| Text | `#2B211B` | 14.7:1 |
| Text secundar | `#6B5D52` | 5.9:1 |
| Linii | `#E3DACD` | — |
| Accent (teracotă) | `#B4471F` | 5.1:1 (text alb pe accent: 5.4:1) |
| Stare „gata" (măsliniu) | `#5B6B3A` | 5.5:1 |

`#C2502A`, teracota luată inițial în calcul, avea doar 4.4:1 și pica WCAG AA pentru text mic, așa că s-a folosit o nuanță puțin mai închisă.

**Fonturile:** Fraunces pentru titluri și DM Sans pentru text, de la Google Fonts, cu fonturi de sistem ca rezervă. Prețurile și cantitățile folosesc cifre tabulare. Scala are 5 trepte (13 / 15 / 18 / 24 / 32 px), iar spațierea folosește multipli de 4 px.

**Componentele:**
- colțuri de 6 px și linii subțiri în loc de umbre;
- focus vizibil la tastatură;
- ținte de atingere de minim 44 px (mai mari pe tichetele din bucătărie);
- tranziții de ~160 ms, dezactivate dacă sistemul cere mișcare redusă (`prefers-reduced-motion`).

**Ce s-a evitat intenționat:**
- gradiente, glassmorphism, umbre mari și grile de carduri identice;
- emoji în loc de icoane, titluri de tip „Welcome to…" și statistici decorative;
- mai mult de o acțiune primară pe ecran sau pe tichet (acțiunile secundare sunt link-uri text);
- butoane fără endpoint real în spate.

**Layout pe dispozitive:** studentul e gândit întâi pentru telefon (bara cu totalul rămâne fixă jos doar pe telefon). Bucătăria folosește 4 coloane pe ecran lat, 2 pe tabletă și 1 pe telefon, cu text mare. Adminul e gândit pentru desktop, cu tabele și un singur grafic.

**Decizii de comportament:**
- **„Neridicată" apare doar la comenzile „Gata de ridicat",** deși API-ul permite no-show din orice status activ. Scopul e să nu se apese din greșeală.
- **Intervalele de ridicare oferite sunt 11:00–15:00, din 15 în 15 minute.** E o alegere a interfeței; backend-ul acceptă orice fereastră de exact 15 minute.
- **Tabloul bucătăriei și pagina comenzii se reîmprospătează la 10 secunde,** pentru că statusul „Aproape gata" îl setează automat serverul.
- **„Creează meniul" verifică întâi dacă meniul există deja,** pentru că backend-ul permite două meniuri pe aceeași dată.

## 3. Limitări cunoscute și ce nu s-a făcut

- **Fără autentificare:** interfața folosește doar rutele `/api/v1`, care au rămas anonime. Rutele `/api/v2` (protejate cu Keycloak/JWT) nu sunt folosite, deci nu e nevoie de Keycloak pornit. Rolul se alege din antet, iar studentul se „identifică" doar după telefon (ID-ul se ține în `localStorage`).
- **Alergiile se aleg doar la crearea profilului.** Există `PATCH /api/v1/student/{id}/allergies`, dar nu am făcut încă un ecran de editare a profilului.
- **Fără opțiunea „fără un ingredient":** `POST /orders` acceptă `removedIngredients`, dar `GET` pe comenzi nu îl întoarce (`GetOrdersHandler`, `GetOrderByIdHandler`), deci bucătăria nu l-ar vedea.
- **Nu s-au făcut intenționat:**
  - editarea catalogului de feluri (nume, preț, imagine) și afișarea imaginilor (URL-urile din datele demo nu se încarcă);
  - ștergerea comenzilor și a studenților;
  - schimbarea liberă a statusului (`PUT /orders/{id}`), care ocolește regulile de tranziție;
  - butonul manual „Aproape gata".
- **Datele de prognoză și sugestie sunt sintetice,** deci cifrele sunt orientative. Pagina o spune explicit.
- **„Valoare comenzi" din raport** e suma tuturor comenzilor neanulate, așa cum o calculează API-ul (inclusiv neridicate și în lucru), nu banii încasați. Pagina are o notă explicativă.
- **Filtrarea pe zi a tabloului bucătăriei se face în browser,** pentru că `GET /kitchen/orders` nu are filtru pe dată.
- **Fusul orar:** fereastra de ridicare se trimite ca oră locală fără fus orar, iar regula de 10:00 din backend folosește tot ora locală. Expirarea (no-show) și limitele sugestiei folosesc însă UTC, deci pot apărea decalaje de ~2 ore în România.
- **Prețurile apar în moneda din date** (datele demo sunt în USD); nu se fac conversii.
- **Nu există teste automate pentru interfață în suita .NET.** Verificările sunt scripturi Playwright rulate de mână (`web/scripts/`).

**Observații pentru backend** (doar semnalate, nu s-a modificat nimic):
1. `removedIngredients` lipsește din `OrderLineDto` în `GetOrdersHandler.cs` și `GetOrderByIdHandler.cs`.
2. Se pot crea două meniuri pe aceeași dată.
3. `orderHistory` al studentului nu se actualizează la plasarea unei comenzi.
4. Corpul unui JSON invalid întoarce 400 cu stack trace complet (în Development).

## 4. Verificare manuală cap-coadă

Pregătire: pornește API-ul și interfața (vezi `web/README.md`). Ca să ai date demo, poți porni API-ul cu `-- --recreate-db`.

1. **Bucătărie → Meniul zilei.** Alege ziua de mâine. Dacă nu există meniu, apasă „Creează meniul", apoi adaugă 2–3 feluri (din sugestie cu „Adaugă în meniu" sau din „Adaugă din catalog").
2. **Student.** Intră cu telefonul unui student existent (îl găsești în Swagger, `GET /api/v1/student`) sau creează un profil.
3. Alege **Mâine**, pune porții la 1–2 feluri, alege un interval și apasă **Plasează comanda**. Ajungi pe pagina comenzii, cu statusul „Plasată".
4. **Bucătărie → Comenzi.** Alege ziua de mâine în câmpul „Ziua ridicării". Comanda apare în coloana „Plasate", la intervalul ales. Codul `#XXXX` de pe tichet sunt ultimele 4 caractere din ID-ul comenzii, pe care îl vezi în adresa paginii studentului (`/student/comanda/{id}`).
5. Apasă **Confirmă**: comanda trece în „Se gătesc". Pe pagina studentului (se actualizează singură în 10 s) apare „Se gătește" și „Estimare: gata între HH:mm și HH:mm".
6. Opțional, așteaptă: după câteva minute, serverul o mută singur în „Aproape gata".
7. Apasă **Gata**: comanda trece în „Gata de ridicat", iar studentul vede pasul 4 activ.
8. Apasă **Ridicată**: comanda dispare din coloane și crește contorul „Ridicată" de sub tablou.
9. **Admin → Raport zilnic.** Alege ziua de mâine: apare comanda numărată la „Ridicate".
10. **Anulare:** plasează încă o comandă ca student și apasă „Anulează comanda" → „Da, anulează". Statusul devine „Anulată". Dacă încerci să anulezi după ce bucătăria a confirmat, apare un mesaj că nu se mai poate.
11. **Eroare:** oprește API-ul și reîncarcă o pagină. Trebuie să apară „Nu putem contacta serverul…" cu butonul „Încearcă din nou".

Aceleași fluxuri se pot rula automat (din `web/`, cu API-ul și `npm run dev` pornite):

```powershell
npx playwright install chromium     # o singură dată
node scripts/e2e-student.mjs screenshots/flow
node scripts/e2e-kitchen.mjs screenshots/flow
node scripts/e2e-admin.mjs
npm run screenshots
```

Atenție: scripturile `e2e-*` **scriu în baza locală** (comenzi și meniuri de test). `e2e-kitchen` apasă și „Marchează ca neridicate comenzile expirate", care afectează toate comenzile vechi. `npm run screenshots` doar citește.

## 5. Modificări în afara folderului `web/`

- Acest fișier, `docs/WEB_SETUP.md`.
- **O singură linie în `Features/Kitchen/KitchenEndpoints.cs`** (commit separat): la merge-ul care a adus Keycloak (`e5572d4`) s-a pierdut `GetDailyMenuSuggestionEndpoint.Map(dailyGroup);`, deci `GET /api/v1/kitchen/dailymenus/suggestion` răspundea 404, iar 9 teste din `GetDailyMenuSuggestionTests` picau pe `dev`. Linia a fost pusă înapoi în același grup ca în commit-ul original (`cc55da1`): pe v2 cere rolul de bucătărie, pe v1 rămâne anonimă.

Restul codului backend, testele și fișierele de configurare nu au fost modificate. CI-ul (`.github/workflows/ci.yml`) rulează doar `dotnet restore/build/test` și nu atinge `web/`.

Singurele efecte în afara repo-ului au fost la nivel local:
- Node.js LTS instalat pe calculator, cu `winget`;
- datele de test din `campus_canteen.db`, care e ignorat de git.
