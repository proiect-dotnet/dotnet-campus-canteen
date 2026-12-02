# Interfața web: Cantina din campus

Interfață web pentru API-ul CampusCanteen (Vite + React + TypeScript). Are trei roluri:

- **Student** (gândit pentru telefon): își creează profilul (opțional cu alergii), vede meniul zilei cu alergenii fiecărui fel, plasează o comandă cu interval de ridicare (cu avertisment și confirmare dacă un fel conține un alergen de-al lui), urmărește statusul și estimarea de timp și anulează cât timp comanda e încă „Plasată". Dacă are prea multe comenzi neridicate, vede până când e restricționat.
- **Bucătărie** (tabletă sau monitor lat): tablou cu comenzile pe coloane de status (Confirmă → Gata → Ridicată) și pagina „Meniul zilei", cu sugestia calculată separat de meniul creat.
- **Admin** (desktop): raportul zilnic, stocul curent (cu modificare) și prognoza de comenzi și ingrediente.

> **Nu există autentificare reală.** Rolul se schimbă din comutatorul din antet (Student · Bucătărie · Admin), doar ca demonstrație. Interfața folosește doar rutele anonime `/api/v1`, deci **nu ai nevoie de Keycloak** ca s-o rulezi.

Detalii despre ce face fiecare ecran, endpoint-urile folosite și deciziile luate sunt în [`docs/WEB_SETUP.md`](../docs/WEB_SETUP.md).

## Cerințe

| Ce | De unde | Verificare |
|---|---|---|
| Node.js LTS (include npm) | https://nodejs.org | `node -v` și `npm -v` |
| .NET 10 SDK | https://dotnet.microsoft.com/download | `dotnet --version` (trebuie să înceapă cu `10.`) |

## Pornire (PowerShell, Windows)

Ai nevoie de **două terminale deschise în paralel**. Pornește **întâi API-ul**, apoi interfața.

**Terminalul 1: API-ul .NET**

1. Mergi în folderul repo-ului:
   ```powershell
   cd C:\cale\catre\dotnet-campus-canteen
   ```
2. Pornește API-ul:
   ```powershell
   dotnet run --launch-profile http
   ```
3. Așteaptă mesajul `Now listening on: http://localhost:5119`. Swagger e la http://localhost:5119/swagger.

**Terminalul 2: interfața**

4. Mergi în folderul `web`:
   ```powershell
   cd C:\cale\catre\dotnet-campus-canteen\web
   ```
5. Instalează dependențele (doar prima dată și după ce se schimbă `package-lock.json`):
   ```powershell
   npm ci
   ```
   `npm ci` instalează exact versiunile din `package-lock.json`. Folosește `npm install <pachet>` doar când adaugi o dependență nouă.
6. Pornește interfața:
   ```powershell
   npm run dev
   ```
7. Deschide în browser **http://localhost:5173**. Dacă portul 5173 e ocupat, Vite alege altul și îl afișează în terminal (`Local: http://localhost:...`).

Ca să te oprești: `Ctrl+C` în fiecare terminal.

## Cum vorbește interfața cu API-ul

Interfața cheamă doar adrese relative, de forma `/api/v1/...`. În `vite.config.ts`, un **proxy** trimite tot ce începe cu `/api` către `http://localhost:5119`.
Browserul vede o singură adresă (`localhost:5173`), deci **nu e nevoie de CORS** și backend-ul rămâne neschimbat.
Dacă API-ul rulează pe alt port, schimbă `target` în `vite.config.ts`.

## Probleme frecvente

**„npm : The term 'npm' is not recognized…"**
Node.js nu e instalat, sau terminalul (ori editorul: Rider, VS Code) era deschis dinainte de instalare.
Instalează Node.js LTS, apoi închide și redeschide terminalul. Dacă terminalul e în editor, redeschide tot editorul.
Variantă rapidă, doar pentru terminalul curent:
```powershell
$env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")
```

**„…npm.ps1 cannot be loaded because running scripts is disabled on this system" (execution policy)**
```powershell
Set-ExecutionPolicy -Scope CurrentUser RemoteSigned
```

**Erori `no such table` sau `no such column` de la API** (de exemplu `no such column: m.ExplicitAllergens` sau `s.Allergies`)
Fișierul local `campus_canteen.db` a fost creat cu o versiune mai veche a schemei. Proiectul folosește `EnsureCreated`, fără migrații, deci o bază existentă nu primește automat coloanele noi (alergenii au fost adăugați recent pe `dev`). Oprește API-ul (`Ctrl+C`), apoi pornește-l cu:
```powershell
dotnet run --launch-profile http -- --recreate-db
```
Această comandă șterge baza și o recreează cu date demo generate aleatoriu (meniuri, studenți, stoc). **Toate datele locale se pierd.**
Poți șterge și de mână `campus_canteen.db`, `campus_canteen.db-shm` și `campus_canteen.db-wal` din rădăcina repo-ului (cu API-ul oprit).
Atenție însă: o pornire simplă, fără `--recreate-db`, creează o bază **goală**, fără meniuri și fără studenți, deci interfața nu va avea ce afișa.

**Port ocupat**
- API (5119): oprește cealaltă instanță a API-ului (alt terminal, Rider sau Visual Studio). Ca să afli ce proces ține portul:
  ```powershell
  Get-NetTCPConnection -LocalPort 5119 | Select-Object OwningProcess
  ```
- Interfață (5173): Vite trece singur pe portul următor; folosește adresa afișată în terminal.

**Interfața afișează „Nu putem contacta serverul"**
API-ul nu rulează sau rulează pe alt port decât 5119. Pornește-l (Terminalul 1) și apasă „Încearcă din nou".

**Pagina studentului e goală („Meniul … nu a fost publicat încă")**
Nu există meniu pentru ziua aleasă. Creează-l din Bucătărie → Meniul zilei → „Creează meniul", apoi adaugă felurile.
Pentru a intra ca student îți trebuie numărul de telefon al unui student existent: îl găsești în Swagger (`GET /api/v1/student`) sau îți creezi profil din pagina de student.

## Comenzi utile

| Comandă (din `web/`) | Ce face |
|---|---|
| `npm run dev` | pornește interfața în modul de dezvoltare (cu proxy) |
| `npm ci` | instalează exact dependențele din `package-lock.json` |
| `npm run build` | verifică tipurile TypeScript și construiește versiunea finală în `web/dist/` |
| `npm run screenshots` | capturi ale tuturor paginilor la 390, 1024 și 1440 px, în `web/screenshots/` (cere API + `npm run dev` pornite și `npx playwright install chromium` rulat o dată) |
