# Plan de îmbunătățiri — Campus Canteen

Data analizei: 2026-12-17. Proiect .NET 11 + React/Vite, arhitectură curată (Domain / Features / Infrastructure), 215 fișiere de test pe backend, migrații EF reale.

Proiectul e matur și bine construit. Nu are datorie tehnică evidentă (zero `TODO`/`FIXME` în sursă). Îmbunătățirile de mai jos sunt lucruri **lipsă**, nu reparații — ordonate de la cel mai valoros/ieftin la cel mai mare.

---

## Sumar (ce și de ce)

| # | Îmbunătățire | De ce contează | Efort |
|---|---|---|---|
| 1 | Endpoint `/health` (health checks) | Render/containerul nu poate verifica dacă app-ul e viu; deploy-uri oarbe | mic |
| 2 | Rate limiting pe `/api/v2` | API public fără limită de cereri → abuz, cost, DoS | mic |
| 3 | README: corectează secțiuni învechite | Induce userul în eroare (vezi mai jos) | mic |
| 4 | Teste unitare pentru frontend (`web/`) | Backend are 215 teste, frontend are 0 | mediu |
| 5 | Gate de coverage în CI | Coverage se măsoară, dar nimic nu-l impune | mic |
| 6 | Logare structurată + correlation id | Debug greu în producție fără trasabilitate | mediu |
| 7 | HTTPS redirect / HSTS în producție | Securitate transport pentru surface-ul v2 | mic |
| 8 | i18n: finalizează engleza *sau* actualizează docul | README spune „engleza e schelet", dar e completă | mic |

---

## Detalii și pași de implementare

### 1. Health checks (`/health`, `/health/ready`)

**Problema.** `Program.cs` nu înregistrează niciun health check. Dockerfile-ul țintește Render, care verifică starea printr-un endpoint. Fără el, orchestratorul nu știe dacă app-ul e gata sau mort.

**Pași:**
1. În `Program.cs`, după `AddProblemDetails()`:
   ```csharp
   builder.Services.AddHealthChecks()
       .AddDbContextCheck<CampusCanteenDbContext>("db");
   ```
2. După `app.MapEndpoints()`:
   ```csharp
   app.MapHealthChecks("/health");          // liveness: procesul răspunde
   app.MapHealthChecks("/health/ready");    // readiness: + baza de date
   ```
3. Opțional: check pentru RabbitMQ când `RabbitMq:Enabled` e `true` (pachet `AspNetCore.HealthChecks.Rabbitmq`).
4. Adaugă în Dockerfile un `HEALTHCHECK` sau setează ruta în config-ul Render.
5. Test de integrare: `GET /health` → `200`, corpul conține `Healthy`.

**Verificare:** `curl http://localhost:5119/health` întoarce `200 Healthy`.

---

### 2. Rate limiting pe surface-ul autentificat

**Problema.** Nicio limită de cereri. Un client (sau atacator) poate inunda `/api/v2` — mai ales endpoint-urile de comandă și de claim pe oferte, care scriu în baza de date.

**Pași:**
1. Folosește middleware-ul nativ .NET (`Microsoft.AspNetCore.RateLimiting`, nu e pachet nou):
   ```csharp
   builder.Services.AddRateLimiter(o =>
   {
       o.RejectionStatusCode = 429;
       o.AddFixedWindowLimiter("per-user", opt =>
       {
           opt.Window = TimeSpan.FromMinutes(1);
           opt.PermitLimit = 100;
       });
   });
   ```
2. `app.UseRateLimiter();` înainte de `UseAuthorization`.
3. Aplică politica pe grupul v2 (sau pe endpoint-urile de scriere: comenzi, claim oferte).
4. Partiționează pe `sub`-ul din token (per-user), nu pe IP, pentru surface-ul autentificat.
5. Test: a `PermitLimit+1`-a cerere rapidă → `429`.

**Risc:** o limită prea strictă blochează useri reali. Începe larg (100/min) și ajusteaz-o.

---

### 3. README — secțiuni învechite (corectură, nu cod)

Analiza a găsit trei afirmații din `README.md` care nu mai sunt adevărate. Induc userul în eroare:

- **„Șterge `campus_canteen.db` dacă apare `no such column`".** Nu mai e nevoie. `DatabaseExtensions.InitializeDatabaseAsync` rulează acum `db.Database.MigrateAsync()` la pornire, deci baza se migrează singură. Scoate avertismentele de „delete the db" (apar de ~3 ori).
- **„Engleza e schelet (scaffolded)".** Fals: `web/src/i18n/en.json` are **354** chei, exact ca `ro.json`, fără valori goale. Engleza e completă. Actualizează docul.
- **Comitte `campus_canteen.db` în repo** (139 KB). O bază SQLite versionată se desincronizează de migrații. Adaug-o în `.gitignore` și scoate-o din repo (`git rm --cached campus_canteen.db`); se recreează oricum la pornire.

---

### 4. Teste pentru frontend-ul React (`web/`)

**Problema.** Backend-ul are 215 fișiere de test. Frontend-ul are **0** teste proprii — doar Playwright pentru screenshot-uri. Logica de client (conversie valutară afișată, stări de comandă, numărătoarea pentru oferte, formularele) nu e acoperită.

**Pași:**
1. Adaugă Vitest + Testing Library:
   ```
   npm i -D vitest @testing-library/react @testing-library/jest-dom jsdom
   ```
2. `vitest.config.ts` cu `environment: 'jsdom'`; script `"test": "vitest"` în `package.json`.
3. Primele teste, pe logica cu cel mai mare risc:
   - afișarea prețului RON→EUR (rotunjire, rata de fallback);
   - tranzițiile de stare a comenzii și banner-ul de penalizare;
   - countdown-ul și starea „rezervat deja" (409) pe oferte;
   - comutatorul de limbă/valută.
4. Adaugă pasul în CI (vezi #5).

**Verificare:** `npm test` în `web/` rulează și trece.

---

### 5. Gate de coverage în CI

**Problema.** README documentează cum se generează coverage, dar `ci.yml` rulează doar `dotnet test` fără să colecteze sau să impună un prag. Coverage poate scădea neobservat.

**Pași:**
1. În `.github/workflows/ci.yml`, pasul de test:
   ```yaml
   - name: Test
     run: dotnet test --no-build -c Release --collect:"XPlat Code Coverage"
   ```
2. Adaugă un pas care publică raportul (artifact) și, opțional, impune un prag minim (ex. ThresholdStat prin `reportgenerator` sau `coverlet` cu `/p:Threshold=70`).
3. Adaugă job separat pentru `web/`: `npm ci && npm run build && npm test` (după #4).
4. Pune `web/` build în CI chiar și fără teste — acum frontend-ul nu e compilat deloc în pipeline.

**Risc:** pragul prea mare oprește PR-uri legitime. Pune-l sub coverage-ul actual și urcă-l treptat.

---

### 6. Logare structurată + correlation id

**Problema.** Logging-ul e cel implicit din ASP.NET. În producție (outbox, relay RabbitMQ, consumer SignalR, poller de curs) e greu să urmărești un flux fără id de corelare.

**Pași:**
1. Adaugă Serilog (`Serilog.AspNetCore`) cu sink de consolă JSON — merge bine cu agregatoarele de log.
2. `app.UseSerilogRequestLogging();` pentru o linie pe cerere cu durată și status.
3. Adaugă un `TraceId`/correlation id propagat prin outbox → relay → consumer, ca un event de comandă să fie urmărit cap-coadă.
4. Păstrează nivelurile din `appsettings.json`.

**Notă:** proiectul deja menționează „structured logs + metrici `CampusCanteen.Outbox`", deci există o bază de observabilitate; asta o extinde la cereri HTTP și corelare.

---

### 7. HTTPS redirect / HSTS în producție

**Problema.** `Program.cs` nu are `UseHttpsRedirection` / `UseHsts`. Surface-ul `/api/v2` poartă token-uri Keycloak; în producție trebuie să fie doar pe HTTPS.

**Pași:**
1. În producție (nu în Development, unde e http local):
   ```csharp
   if (!app.Environment.IsDevelopment())
   {
       app.UseHsts();
       app.UseHttpsRedirection();
   }
   ```
2. Atenție la hosting: pe Render TLS se termină la proxy, deci configurează `ForwardedHeaders` (`UseForwardedHeaders`) ca schema să fie citită corect din `X-Forwarded-Proto`.

**Risc:** fără `ForwardedHeaders` corect, redirectul poate intra în buclă în spatele unui proxy. Testează pe staging.

---

### 8. i18n — decizie

Engleza e deja completă (vezi #3). De făcut doar **una**:
- fie actualizezi README-ul să spună că engleza e completă (recomandat, e adevărul);
- fie, dacă vrei o a treia limbă, replici `en.json` ca șablon.

Nu e muncă de cod reală — e aliniere doc↔realitate.

---

## Ordine recomandată de implementare

1. **#3 README** (minute, zero risc) — oprește confuzia.
2. **#1 health** + **#7 HTTPS/HSTS** — gata de producție, efort mic.
3. **#2 rate limiting** — protecție, nativ în .NET.
4. **#5 CI coverage + web build** — prinde regresii.
5. **#4 teste frontend** — cel mai mare efort, cea mai mare acoperire câștigată.
6. **#6 observabilitate** — când intri în operare reală.

Fiecare punct e independent și poate fi un PR separat. Nici unul nu schimbă rute, erori sau reguli existente — toate sunt adăugiri.
