# Interfața web: Cantina din campus

Interfață web pentru API-ul CampusCanteen (Vite + React + TypeScript), cu **conturi reale prin Keycloak** și trei roluri:

| Rol | Unde ajunge după login | Ce poate face |
|---|---|---|
| **Student** (telefon) | `/student` | își completează profilul (telefon, alergii), vede meniul zilei cu alergenii, plasează comenzi (cu avertisment la alergeni), își vede **doar** comenzile lui, urmărește statusul și estimarea „gata între…", anulează cât timp API-ul permite |
| **Bucătar** (tabletă / monitor) | `/bucatarie` | tablou cu comenzile pe statusuri (Confirmă → Gata → Ridicată, „Neridicată" cu confirmare), meniul zilei, sugestia de meniu, „Ce se estimează" pentru următoarele 3 zile |
| **Administrator** (desktop) | `/admin` | raport zilnic, prognoză (cerere, pe feluri, necesar de stoc), stoc, produse, conturi de bucătar; poate face și munca de bucătărie |

Detalii despre arhitectură, endpoint-uri, grafice și decizii: [`docs/WEB_SETUP.md`](../docs/WEB_SETUP.md).

## Cerințe

| Ce | De unde | Verificare |
|---|---|---|
| Node.js LTS (include npm) | https://nodejs.org | `node -v` și `npm -v` |
| .NET 10 SDK | https://dotnet.microsoft.com/download | `dotnet --version` (începe cu `10.`) |
| Docker Desktop (pentru Keycloak) | https://www.docker.com/products/docker-desktop | `docker info` fără eroare |

## Pornire (PowerShell, Windows): trei terminale

Ordinea contează: **Keycloak → API → interfață**.

**Terminalul 1: Keycloak (autentificarea)**
```powershell
cd C:\cale\catre\dotnet-campus-canteen
docker compose up
```
Așteaptă linia `Listening on: http://0.0.0.0:8080` (prima dată durează ~1 minut). Consola de administrare Keycloak: http://localhost:8080 (utilizator `admin`, parolă `admin`, doar local).

**Terminalul 2: API-ul .NET**
```powershell
cd C:\cale\catre\dotnet-campus-canteen
dotnet run --launch-profile http
```
Așteaptă `Now listening on: http://localhost:5119`. Swagger: http://localhost:5119/swagger.

**Terminalul 3: interfața**
```powershell
cd C:\cale\catre\dotnet-campus-canteen\web
npm ci
npm run dev
```
`npm ci` doar prima dată și după ce se schimbă `package-lock.json`. Deschide **http://localhost:5173**.

Ca să te oprești: `Ctrl+C` în fiecare terminal. Datele Keycloak rămân într-un volum Docker între porniri.

## Conturi demo (DOAR pentru dezvoltare)

Vin din `keycloak/import/campus-canteen-realm.json`. Parolele sunt publice în repo, deci nu se folosesc niciodată în afara calculatorului tău.

| Rol | Utilizator | Parolă |
|---|---|---|
| Student | `student1` | `student1` |
| Bucătar | `kitchen1` | `kitchen1` |
| Administrator | `admin1` | `admin123` |

- **Cont nou de student:** pe prima pagină, „Creează cont de student". Înregistrarea publică dă **doar** rolul de student (rolul implicit al realm-ului). Parola: minimum 8 caractere, cel puțin o cifră.
- **Cont de bucătar:** logat ca `admin1`, mergi la **Admin → Bucătari** și completează formularul. Bucătarul primește o parolă temporară și o schimbă la primul login. (Alternativ, din consola Keycloak: Users → Add user, apoi Role mapping → `kitchen-staff`.)
- **Alt administrator:** doar din consola Keycloak (rolul `admin`, plus rolurile `realm-management` view-users, query-users, manage-users, view-realm dacă trebuie să creeze bucătari).

## Cum vorbește interfața cu API-ul

- Interfața cheamă doar rute relative `/api/v2/...`; proxy-ul din `vite.config.ts` le trimite la `http://localhost:5119` (fără CORS).
- Fiecare cerere poartă token-ul Keycloak (`Authorization: Bearer …`). Token-ul stă **doar în memorie**, nu în `localStorage`; la reîncărcarea paginii sesiunea se reia din cookie-ul Keycloak.
- ID-ul studentului nu se trimite din browser: rutele `/api/v2/me/...` îl iau din token.
- Adresa Keycloak vine din variabila `VITE_KEYCLOAK_URL` (implicit `http://localhost:8080`), vezi `.env.example`.
- Ofertele de ultim moment și recomandarea intervalului folosesc rutele noi `/api/v2/me/offers`, `/api/v2/me/offer-claims`, `/api/v2/kitchen/offer-claims`, `/api/v2/admin/reports/food-saved` și `/api/v2/menus/{date}/pickup-windows/recommendation`. Ecranele sunt descrise în [`docs/WEB_SETUP.md`](../docs/WEB_SETUP.md#9-oferte-de-ultim-moment-și-recomandarea-intervalului). Nu există plată: prețurile sunt demonstrative.
- Hub-urile SignalR (`/hubs/stock` pentru alertele de stoc, `/hubs/orders` pentru statusul comenzilor) trec tot prin proxy-ul Vite, cu WebSocket. Conexiunea e deschisă de un singur modul, `src/realtime/realtime.ts`, cu token-ul Keycloak și reconectare automată. Paginile noi, „Stoc live”, „Cumpărături” și „Feedback pe feluri”, sunt descrise în [`docs/WEB_SETUP.md`](../docs/WEB_SETUP.md#10-feedback-pe-feluri-alerte-de-stoc-și-actualizări-live).

## Probleme frecvente

**„npm : The term 'npm' is not recognized…"**
Node.js nu e instalat, sau terminalul (ori editorul) era deschis dinainte de instalare. Instalează Node.js LTS și redeschide terminalul/editorul. Variantă rapidă, doar pentru terminalul curent:
```powershell
$env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")
```

**„…npm.ps1 cannot be loaded because running scripts is disabled"**
```powershell
Set-ExecutionPolicy -Scope CurrentUser RemoteSigned
```

**Erori `no such table` / `no such column` de la API** (ex. `no such column: m.ExplicitAllergens`, `s.Allergies`, sau tabela `StudentAccounts`)
Baza locală `campus_canteen.db` are schema veche. Proiectul folosește `EnsureCreated` (fără migrații), deci o bază existentă nu primește tabelele/coloanele noi. Oprește API-ul și pornește-l o dată cu:
```powershell
dotnet run --launch-profile http -- --recreate-db
```
Comanda **șterge baza și o recreează cu date demo** (meniuri, studenți, stoc). **Datele locale se pierd.** După asta, studenții din Keycloak își completează din nou profilul la primul login.

**Keycloak nu pornește: `ports are not available … 8080`**
Portul 8080 e ocupat de alt program (des întâlnit: Oracle Database, procesul `TNSLSNR`). Verifică:
```powershell
Get-NetTCPConnection -LocalPort 8080 -State Listen | Select-Object OwningProcess
```
Rulează Keycloak pe 8081, fără să modifici fișierele comune:
1. În rădăcina repo-ului, creează `docker-compose.override.yaml` (e în `.gitignore`, nu se comite):
   ```yaml
   services:
     keycloak:
       ports: !override
         - "8081:8080"
   ```
2. Terminalul 2 (API), înainte de `dotnet run`:
   ```powershell
   $env:Keycloak__Authority = "http://localhost:8081/realms/campus-canteen"
   ```
3. În `web/`, creează `.env.local` (ignorat de git) cu `VITE_KEYCLOAK_URL=http://localhost:8081`, apoi repornește `npm run dev`.

**Modificările din `campus-canteen-realm.json` nu apar (ex. lipsește `admin1`)**
Keycloak importă realm-ul doar la prima pornire și îl sare dacă există deja. Ca să-l reimporți (se pierd conturile create local):
```powershell
docker compose down -v
docker compose up
```

**„Nu putem verifica autentificarea"**
Keycloak nu rulează sau rulează pe alt port decât cel din `VITE_KEYCLOAK_URL`. Pornește Terminalul 1 și apasă „Încearcă din nou".

**„Nu putem contacta serverul"**
API-ul nu rulează pe 5119. Pornește Terminalul 2.

**Port ocupat la API (5119) sau la interfață (5173)**
API: oprește cealaltă instanță (alt terminal, Rider, Visual Studio). Interfață: Vite trece pe portul următor; folosește adresa din terminal. Atenție: Keycloak acceptă doar adrese `http://localhost:*`, deci păstrează `localhost`.

## Comenzi utile (din `web/`)

| Comandă | Ce face |
|---|---|
| `npm ci` | instalează exact dependențele din `package-lock.json` |
| `npm run dev` | interfața în modul de dezvoltare (cu proxy) |
| `npm run build` | verifică TypeScript și construiește în `web/dist/` |
| `npm run screenshots` | capturi ale tuturor zonelor la 390, 1024 și 1440 px, cu login real, în `web/screenshots/` (cere `npx playwright install chromium` o dată) |
| `node scripts/e2e.mjs` | fluxul complet cap-coadă (înregistrare, comandă, bucătărie, admin, 401/403). **Creează date** în Keycloak și în baza locală |

Pentru Keycloak pe alt port, scripturile citesc `KEYCLOAK_URL` (ex. `$env:KEYCLOAK_URL="http://localhost:8081"`).
