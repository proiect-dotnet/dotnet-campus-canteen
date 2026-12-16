# Interfața web: autentificare, roluri, ML și grafice

Ce face interfața din `web/`, cum e legată de API, ce s-a schimbat în backend și de ce.
Pornirea pas cu pas și problemele frecvente sunt în [`web/README.md`](../web/README.md).

## 1. Autentificarea: decizia și motivul

Am comparat trei variante:

| | A. Autentificare proprie în API (parole hash-uite + JWT emis de noi) | B. Simulată doar în interfață | **C. Keycloak (ales)** |
|---|---|---|---|
| Protecție reală | da | **nu**: oricine apelează API-ul direct (curl, Postman) ocolește totul; rolul se schimbă din DevTools | da, standard OIDC + PKCE |
| Raport cu munca echipei | al doilea sistem lângă Keycloak-ul deja integrat (PR #65) | – | construiește peste el |
| Parole în codul nostru | da (hash, blocare, resetare de scris și testat) | – | **niciodată**: parola merge direct la Keycloak |

**Am ales C**, pentru că echipa integrase deja Keycloak (JWT validat de API, rutele `/api/v2` protejate pe roluri, `TestAuthHandler` în teste). Ce lipsea și s-a adăugat:

1. **Rolul `admin`**, plus politica `Admin`. Politica `KitchenStaff` acceptă acum și adminul, care poate acoperi o tură în bucătărie.
2. **Legătura cont ↔ student:** tabela nouă `StudentAccounts` (`sub` din token → `StudentId`). Înainte, orice student logat putea citi sau anula comanda altuia dacă îi știa ID-ul.
3. **Rutele `/api/v2/me/...`:** studentul își vede și își gestionează doar profilul și comenzile lui. ID-ul vine din token, nu din cerere. Comanda altcuiva răspunde **404**, exact ca una inexistentă, ca să nu se poată „ghici" ID-uri.
4. **Înregistrare publică doar pentru studenți:** în realm, `registrationAllowed: true` și rolul implicit (`default-roles-campus-canteen`) conține doar `student`. Conturile de bucătar și de admin le creează adminul.
5. **Reguli în Keycloak:**
   - parolă de minimum 8 caractere, cu cel puțin o cifră;
   - blocare după 5 încercări greșite;
   - token de acces valabil 5 minute, reînnoit automat;
   - sesiune inactivă de 30 de minute;
   - mesaj de login generic („nume sau parolă greșite"), care nu spune dacă există contul;
   - pagini în română (traducerea Keycloak e parțială).

**Unde ține interfața token-ul:** doar în memorie (biblioteca oficială `keycloak-js`).
- `localStorage` ar fi expus la XSS: orice script injectat ar putea citi token-ul.
- Un cookie HttpOnly pe domeniul nostru ar cere un backend intermediar (BFF), prea mult pentru proiect.
- La reîncărcarea paginii, sesiunea se reia din cookie-ul HttpOnly al Keycloak, prin `check-sso`.

**401 vs 403:**
- **401** = lipsește token-ul sau e expirat. Interfața trimite la `/intra?inapoi=<pagina>&motiv=expirat`, iar după login te întoarce exact acolo.
- **403** = ești logat, dar rolul tău nu are voie. Interfața arată „Nu ai acces aici" cu link spre zona ta, nu o pagină goală.

**Ce rămâne deschis (decizie de echipă):** rutele `/api/v1` sunt încă anonime, așa cum le-a lăsat PR-ul cu Keycloak. Interfața folosește doar `/api/v2`, dar protecția reală se poate ocoli prin v1 până când echipa le închide.

## 2. Roluri și permisiuni

| Ce | Student | Bucătar | Admin | Rute (v2) |
|---|---|---|---|---|
| „Cine sunt eu" | ✓ | ✓ | ✓ | `GET /me` |
| Profil propriu (telefon, alergii) | ✓ | – | – | `POST /me/profile` |
| Meniul zilei și catalogul (citire) | ✓ | ✓ | ✓ | `GET /student/menuitem`, `GET /student/dailymenus/date/{zi}` |
| Plasare comandă, comenzile proprii, estimare, anulare, restricție | ✓ (doar ale lui) | – | – | `/me/orders…`, `/me/penalty-status` |
| Tabloul de comenzi (confirmă, gata, ridicată, no-show, expirate) | – | ✓ | ✓ | `/kitchen/orders…` |
| Meniul zilei (creare, adăugare/scoatere) și sugestia de meniu | – | ✓ | ✓ | `/kitchen/dailymenus…` |
| Prognoze (comenzi, istoric, pe feluri, necesar de stoc) | – | ✓ | ✓ | `/kitchen/forecast…` |
| Stoc și produse (scriere) | – | ✓ (așa era deja) | ✓ | `/kitchen/stocks`, `/kitchen/menuitem` |
| Raport zilnic | – | – | ✓ | `/admin/reports/daily` |
| Conturi de bucătar | – | – | ✓ | API-ul de administrare Keycloak (vezi mai jos) |

**Limitări din modelul de date:**
- **„Aproape gata"** nu e o acțiune a bucătarului: îl setează automat serverul (`AlmostReadyBackgroundService`).
- **Ingredientele** sunt un enum fix în cod; se poate modifica doar cantitatea din stoc.

**Conturile de bucătar:** pagina Admin → Bucătari apelează direct API-ul de administrare Keycloak, cu token-ul adminului. `admin1` are rolurile `realm-management`: view-users, query-users, manage-users și view-realm. Pașii sunt trei:
1. creează contul cu parolă temporară;
2. adaugă rolul `kitchen-staff`;
3. scoate rolul implicit, ca bucătarul să nu fie și student.

API-ul nostru nu ține niciun secret de serviciu Keycloak.

## 3. Modificări în backend

Fișiere **noi**:

| Fișier | Rol |
|---|---|
| `Domain/Accounts/StudentAccount.cs`, `IStudentAccountRepository.cs` | legătura cont ↔ student și validarea ei |
| `Infrastructure/Configurations/StudentAccountConfiguration.cs` | tabela `StudentAccounts` (cheie `UserId`, `StudentId` unic, ștergere în cascadă); se încarcă automat prin `ApplyConfigurationsFromAssembly` |
| `Infrastructure/SqliteStudentAccountRepository.cs` | persistența legăturii |
| `Features/Me/**` | 8 slice-uri CQRS: GetMe, CreateMyProfile, GetMyOrders, CreateMyOrder, GetMyOrderById, GetMyOrderReadyTime, CancelMyOrder, GetMyPenaltyStatus; **refolosesc handlerele existente**, doar adaugă verificarea de proprietar |
| `Features/Forecasting/GetOrderHistory/**` | istoricul pe care se antrenează prognoza, pentru graficul „istoric + prognoză" |
| `Features/AccountFeatureExtensions.cs` | înregistrarea serviciilor și maparea rutelor noi, într-un singur loc |

Fișiere **existente** modificate (în total ~14 linii):

| Fișier | Schimbare |
|---|---|
| `Infrastructure/Authentication/AuthorizationPolicies.cs` | constantele `Admin` (politică) și `admin` (rol) |
| `Infrastructure/Authentication/AuthenticationExtensions.cs` | politica `Admin`; `KitchenStaff` acceptă și `admin` |
| `Features/HandlerExtensions.cs` | o linie: `services.AddAccountFeatures();` |
| `Features/EndpointExtensions.cs` | o linie: `app.MapAccountFeatureEndpoints();` |
| `keycloak/import/campus-canteen-realm.json` | rol `admin` + `admin1`, înregistrare, rol implicit, politică de parolă, blocare, limba română, origine 5173 |
| `dotnet-campus-canteen.IntegrationTests/Infrastructure/TestAuthHandler.cs` | antet opțional `X-Test-User`, ca un test să simuleze doi studenți; fără el, comportamentul e identic |
| `.gitignore` | `docker-compose.override.yaml` (override local pentru alt port Keycloak) |

**Teste noi** (27), toate prin HTTP real pe SQLite în memorie, cu verificarea codului de stare, a corpului și a bazei de date:
- `Features/Me/*`: profil creat și legat de cont, 409 la al doilea profil, 403 pentru bucătar, comandă legată de studentul din token, listă cu doar comenzile proprii, 404 pentru comanda altui student (citire, estimare, anulare), restricție;
- `Features/Authorization/AdminRoleAuthorizationTests`: 401 fără token și 403 pentru bucătar pe raportul de admin, 200 pentru admin, adminul poate confirma comenzi, istoricul (200 pentru bucătar, 403 pentru student, 400 la lungime invalidă, ultima zi din istoric = ziua dinaintea primei zile de prognoză).

**Schema s-a schimbat:** bazele locale vechi trebuie recreate (`--recreate-db`, vezi README).

## 4. ML în interfață

| Parte ML | Ecran / rol | Endpoint | Cum se arată |
|---|---|---|---|
| Timp de pregătire (model SDCA) | Student → pagina comenzii | `GET /me/orders/{id}/ready-time` | propoziția „Gata între 13:38 și 13:40" + axă de timp (confirmare → interval estimat → „acum"), nota „Estimare, nu promisiune". Înainte de confirmare: „Estimarea apare după ce bucătăria confirmă comanda." |
| Sugestie de meniu (prognoză pe feluri + stoc + varietate) | Bucătar → Meniul zilei | `GET /kitchen/dailymenus/suggestion` | bare orizontale sortate după porțiile estimate, cu motivul sub nume și „Adaugă în meniu"; panou punctat marcat „Doar o propunere · nu se salvează", lângă „Meniul creat" |
| Prognoza comenzilor (model SSA, interval 95%) | Bucătar: „Ce se estimează" (3 zile); Admin: graficul principal | `GET /kitchen/forecast/orders` + `.../orders/history` | linie: istoric plin (28 de zile), prognoză punctată, bandă „interval estimat" |
| Prognoza pe feluri | Admin → Prognoză | `GET /kitchen/forecast/menuitems` | bare sortate pentru ziua aleasă, cu interval ca „mustață"; sub nume, metoda („model ML" sau „aceeași zi de săptămâna trecută") |
| Necesar vs stoc | Admin → Prognoză | `GET /kitchen/forecast/stock-needs` | bară = necesar, linie verticală = stoc, verdict scris cu icoană („Ajunge" / „Lipsesc 94 buc."); cele care nu ajung, primele |

**Reguli aplicate la fiecare grafic:**
- **Titlul spune concluzia**, calculată din date (ex. „Se estimează ~137 comenzi mâine, cele mai multe miercuri, 9 dec. (~145)"), iar sub el apare „Cum se citește".
- **Fără legendă mare:** etichete directe pe serii, cu o cheie mică sub linie. Istoricul și prognoza diferă prin stil (plin / punctat), culoare și etichetă, nu doar prin culoare.
- **Cifre fără zecimale false**, cu separator românesc și cifre tabulare. Estimările sunt marcate cu „~" și eticheta „Estimare".
- **Onestitate:** fiecare grafic de prognoză spune că modelul e antrenat pe istoric **sintetic**. Intervalul se numește „interval estimat". Nicio cifră nu e inventată în interfață.
- **Accesibilitate:**
  - linia are tooltip la mouse și atingere, iar din tastatură (săgeți, Home/End) citește fiecare zi, anunțată prin `aria-live`;
  - barele au valoarea scrisă lângă ele;
  - fiecare grafic are tabelul „Vezi datele", ascuns implicit.
- **Stări:** scheletul are forma graficului cât se încarcă; lista goală explică de ce; eroarea are „Încearcă din nou".
- **Responsive:** graficele se adaptează la lățimea containerului (container queries). Toate barele au aceeași pistă, deci se pot compara. Pe telefon apar mai puține etichete pe axă, dar aceleași concluzii.

**Biblioteca de grafice:** SVG/HTML propriu, fără Recharts. Cerințele de mai sus (etichete directe, bandă de interval, tastatură, tabel alternativ, format românesc) ar fi cerut lucru împotriva bibliotecii, plus ~100 KB în plus.

## 5. Ecrane și navigație

- **`/intra`**: „Intră în cont" și „Creează cont de student" (paginile Keycloak). În dezvoltare apare și lista conturilor de test.
- **După login**, fiecare rol ajunge în zona lui. Antetul arată numele, rolul și „Ieși din cont". Nu mai există comutator de rol.
- **Student:** Meniu, Comenzile mele, pagina comenzii. La prima intrare: completarea profilului.
- **Bucătar:** Comenzi (tablou), Meniul zilei.
- **Admin:** Raport zilnic, Prognoză, Stoc, Produse, Bucătari, plus grupul „Bucătărie" (Comenzi, Meniul zilei).

**Dependențe noi:**
- `keycloak-js` (clientul oficial OIDC);
- `lucide-react` (icoane);
- `@fontsource-variable/fraunces` și `@fontsource-variable/dm-sans` (fonturi servite local, fără cereri spre Google).

## 6. Design

- Fundal off-white cald (`#faf7f2`), text cafeniu-închis, un singur accent (teracotă `#b4471f`). Culori de stare consecvente: verde-măsliniu = gata/ajunge, chihlimbar = estimare/atenție, roșu închis = eroare/lipsă.
- Fraunces pentru titluri, DM Sans pentru text. Colțuri de 6 px, linii subțiri în loc de umbre, spațiere pe multipli de 4 px.
- O singură acțiune primară pe card. Acțiunile rare și ireversibile („Neridicată", „Marchează expiratele", ștergerea unui produs) sunt discrete și cer confirmare.
- Focus vizibil, ținte de minimum 44 px, etichete pe toate câmpurile, `prefers-reduced-motion` respectat.

## 7. Limitări cunoscute

- `/api/v1` rămâne anonim (decizie de echipă, vezi secțiunea 1).
- Paginile de login și de înregistrare sunt ale Keycloak: aspect propriu și traducere parțială în română.
- Alergiile se aleg doar la crearea profilului. Există `PATCH /student/{id}/allergies`, dar nu există încă un ecran „editează profilul" pe `/me`.
- Fără „fără un ingredient" la comandă: `GET` pe comenzi nu întoarce `removedIngredients`, deci bucătăria nu l-ar vedea.
- Graficele de prognoză se bazează pe istoric sintetic, iar raportul zilnic pe comenzile reale. Nu le amestecăm.
- Fusul orar: ferestrele de ridicare sunt în ora locală, dar unele reguli din backend folosesc UTC.

## 8. Verificare

Automat, cu API-ul, Keycloak și `npm run dev` pornite:
```powershell
cd web
node scripts/e2e.mjs        # 24 de verificări cap-coadă, inclusiv 401/403/404
npm run screenshots         # capturi la 390, 1024, 1440 px pentru fiecare zonă
```
`e2e.mjs` parcurge tot fluxul:
1. înregistrare student → profil cu alergie → comandă cu avertisment de alergeni;
2. student pe `/admin` → „Nu ai acces aici";
3. API: fără token 401, student pe rute de admin sau bucătărie 403, comanda altui student 404;
4. bucătarul confirmă, iar studentul vede estimarea ML; apoi Gata → Ridicată;
5. sugestia de meniu;
6. login care păstrează pagina dorită;
7. raportul și prognoza (inclusiv tooltip din tastatură);
8. adminul creează un bucătar, care intră, își schimbă parola temporară și ajunge la `/bucatarie`;
9. „Ieși din cont".

Backend: `dotnet test` rulează toate testele, inclusiv cele 27 noi.

## 9. Oferte de ultim moment și recomandarea intervalului

Regulile din backend, endpoint-urile și configurarea sunt în [`README.md`](../README.md#oferte-de-ultim-moment-și-recomandarea-intervalului-de-ridicare). Aici e doar partea de interfață.

**Student (pagina Meniu):**
- Secțiunea **„Oferte de ultim moment”**, sub alegerea zilei. Fiecare ofertă arată felul, prețul vechi tăiat, prețul nou, reducerea (`−50%`) și **timpul rămas** (`◷ încă 12 min`, cu chihlimbar sub 10 minute). Are un singur buton, **„Rezervă”**.
- Stări: schelet la încărcare, „Nicio ofertă acum.” când e goală, eroare cu „Încearcă din nou”, plus „× Luată deja” (altcineva a fost mai rapid, `409`) și „× Expirată”. Dacă felul conține o alergie din profil, primul click afișează avertismentul, iar butonul devine „Confirm și rezerv”.
- Rezervările de azi apar deasupra listei, cu „✓ Rezervat”.
- Lista se reîmprospătează la 20 de secunde (fără timp real, după cerință), iar timpul rămas la 15 secunde.

**Student (alegerea intervalului):**
- Deasupra intervalelor apare motivul recomandării, venit de la server („★ Cel mai liniștit: 12:45, 3 comenzi programate.”). Fundalul e verde-măsliniu când există o recomandare și chihlimbar când nu există.
- Fiecare interval are o **bară de încărcare** (comenzi programate din capacitate). Textul de lângă ea („4 / 20 locuri ocupate”) spune același lucru în cifre.
- Intervalul recomandat are eticheta text **„★ Recomandat”** și o bordură măslinie, deci nu se bazează doar pe culoare. Intervalele în care comanda n-ar fi gata scriu „Prea devreme: comanda nu e gata până atunci”.
- Recomandarea se recalculează când se schimbă coșul (timpul de gătire depinde de porții). Butonul primar rămâne unul singur: „Plasează comanda”.

**Bucătar (tabla de comenzi):** panoul **„Oferte rezervate · gata de ridicat”** apare deasupra coloanelor doar când există rezervări. Arată felul, prețul, numele studentului și butonul „Ridicată”.

**Admin (raport zilnic):** caseta **„X din Y porții neridicate au fost salvate (Z%)”**, cu o bară și o legendă text (salvate / ridicate deja / aruncate). Datele vin din `GET /api/v2/admin/reports/food-saved`, separat de raportul zilnic.

**Limitări:** nu există plată, iar prețurile sunt demonstrative. Ofertele nu apar în timp real, ci la următoarea reîmprospătare. Un student vede rezervarea doar în secțiunea de oferte, nu și în „Comenzile mele” (rezervarea nu e o comandă nouă).

## 10. Feedback pe feluri, alerte de stoc și actualizări live

Regulile din backend, endpoint-urile și configurarea sunt în [`README.md`](../README.md#feedback-pe-feluri-și-alerte-de-stoc). Aici e doar partea de interfață.

**Conexiunea live (`web/src/realtime/realtime.ts`):** un singur modul deschide conexiunile SignalR (biblioteca oficială `@microsoft/signalr`), câte una pe hub, partajată de toate paginile.
- Token-ul Keycloak se trimite la fiecare (re)conectare, prin `accessTokenFactory`.
- Reconectarea e automată, cu pauze tot mai mari (1 s, 2 s, 4 s … maximum 30 s), fără să renunțe.
- Cât timp conexiunea e căzută, paginile se reîmprospătează periodic. După reconectare se reîncarcă o dată, ca să prindă ce s-a pierdut.
- Handler-ele se înregistrează o singură dată pe conexiune, deci nu apar dubluri după reconectare.
- La „Ieși din cont” conexiunile se închid înainte de delogarea din Keycloak.
- Indicatorul discret („Actualizare live” / „Se reconectează…” / „Fără conexiune live, se reîmprospătează periodic”) e scris în cuvinte, deci nu depinde de culoare.
- `vite.config.ts` trimite și `/hubs` (cu WebSocket) la API.

**Bucătar și admin:**
- **Banner de alertă**, sub meniu, pe toate paginile: „Stoc pentru mâine (estimare): 2 ingrediente nu ajung, 1 ingredient e la limită.”, cu numele ingredientelor, un link „Vezi stocul” și un buton de ascundere. Schimbările sunt anunțate cititoarelor de ecran cu `aria-live="polite"`. O alertă nouă reapare chiar dacă cea veche a fost ascunsă.
- **Stoc live** (`/bucatarie/stoc`): pe fiecare ingredient, o bară cu necesarul estimat pentru mâine și o linie verticală pentru stocul de acum. Verdictul e scris („Ajunge”, „Atenție”, „Lipsesc 29 buc.”), cu icoane diferite. Tabelul alternativ e la „Vezi datele”. Nu se afișează o oră a epuizării (nu există date pe ore).
- **Cumpărături** (`/bucatarie/cumparaturi`): ziua (de mâine până la 14 zile), marja (+0/+10/+20/+30%), tabelul cu ce trebuie cumpărat și costul estimat, plus „Descarcă CSV”.
- **Feedback pe feluri** (`/bucatarie/feedback`): bare orizontale cu nota netezită (1–5), sortate de la cea mai mare. Sub fiecare nume: numărul de evaluări, distribuția scrisă („1★ 0 2★ 1 …”) și tendința cu săgeată și text („în scădere (2,1 în ultimele 14 zile, 3,2 înainte)”). Urmează felurile cu „prea puține evaluări” și ultimele comentarii, anonime, afișate ca text simplu.

**Student:**
- În meniu, nota felului: „★ 4,2 (6 evaluări)” peste prag, „prea puține evaluări (3 evaluări)” sub prag.
- „Comenzile mele” și pagina unei comenzi se reîmprospătează imediat la evenimentul existent `OrderStatusChanged` de pe `/hubs/orders`. Interogarea periodică de dinainte rămâne, pentru când evenimentele nu ajung (de exemplu cu RabbitMQ oprit).

**Limitări:** tabla bucătarului și ofertele de ultim moment nu primesc evenimente din backend, deci rămân pe reîmprospătare periodică. Alertele compară doar cu ziua de mâine. Starea alertelor e în memoria serverului.

**Verificare:** `npm run build`. Scriptul `node scripts/e2e.mjs` are pași noi: `403` pentru student pe rutele noi, agregarea fără date de student, „Feedback pe feluri”, „Stoc live” conectat și descărcarea CSV. Are nevoie de Keycloak pornit.

## 11. Plata, moneda și limba (RON/EUR, cash/card, i18n)

**Plata (cash / card):** la plasarea comenzii studentul alege **numerar** sau **card**. `paymentMethod` călătorește ca **număr** (`Cash = 0`, `Card = 1`). O comandă cu cardul pornește în `AwaitingPayment` și nu apare la bucătărie până nu e confirmată plata; ecranul de plată e la `/student/plata/:id`. Cu provider-ul implicit **Fake** (`Payments:Provider="Fake"`) plata se confirmă automat, fără Stripe real. Regulile de backend (confirm/fail, restock la eșec, webhook semnat) sunt în [`README.md`](../README.md#payments-cash-vs-card).

- `web/.env.example` conține **`VITE_STRIPE_PUBLISHABLE_KEY`** (gol implicit). E nevoie de ea **doar** pentru plata reală cu cardul, când backend-ul rulează cu `Payments:Provider="Stripe"`. Nu pune chei secrete (`sk_...`) în `.env`: fișierul ajunge în pachetul din browser.
- **Apple Pay / Google Pay** nu apar pe `http://localhost` (au nevoie de origine HTTPS de încredere); introducerea cardului funcționează oricum.

**Moneda (RON canonic, EUR afișat):** prețurile sunt în **RON**. Conversia în EUR e **doar pentru afișare**, dintr-o rată vie (`GET /api/v1/exchange-rate`, Frankfurter, fallback 5.0). Comutatorul de monedă din antet schimbă doar afișarea.

**Limba (react-i18next):** antetul are un comutator de **limbă** (română completă, engleză schițată) și de **monedă** (RON / EUR). Textele vin din `react-i18next`.

**Setări live (admin):** pagina **`/admin/setari`** editează secțiunile operaționale din `appsettings.json` prin `GET`/`PUT /api/v1/admin/settings`, fără repornire. Secretele (chei Stripe, string-uri de conexiune) nu sunt editabile aici.
