# Jurnal Execuție Prompt-uri & Skill-uri

## Etapa 2: Persistență EF Core + SQLite pentru Stocks și Ingredients

### 1. Prompt Rulat
```text
Execută skill-ul nou creat .claude/skills/efcore-sqlite-repositories/SKILL.md pentru a implementa persistența SQLite pentru Stocks și Ingredients:

1. Implementare persistență (Infrastructure):
   - Respectă strict regulile și exemplele din .claude/skills/efcore-sqlite-repositories/SKILL.md.
   - Asigură-te că entitatea sau configurația asociată stocurilor/ingredientelor este configurată corespunzător în Infrastructure/Configurations/ și inclusă în AppDbContext.
   - Creează Infrastructure/SqliteStockRepository.cs implementând interfața IStockRepository. Tratează erorile prin Result (fără excepții nearuncate).
   - În Infrastructure/DatabaseExtensions.cs, înlocuiește înregistrarea veche InMemoryStockRepository cu SqliteStockRepository înregistrat ca Scoped.
   - Șterge fișierul Infrastructure/InMemoryStockRepository.cs dacă a fost complet înlocuit.

2. Reguli stricte de integritate:
   - NU modifica niciun fișier din Domain/** și niciun fișier din Features/** (handlerele și feliile rămân 100% neschimbate).
   - Nu efectua rescrieri inutile de fișiere existente; folosește modificări chirurgicale.

3. Teste pentru noul repository SQLite:
   - Adaugă teste unitare/de persistență pentru SqliteStockRepository.
   - Nume clasă: SqliteStockRepositoryTests.
   - Nume metode: Given_<state>_When_<action>_Then_<expected>.
   - Structură: Arrange - Act - Assert (cu linii goale între blocuri).
   - Folosește xUnit, FluentAssertions (fără librării de mocking extern, folosește un SQLite in-memory DbContext real/deschis per test).

4. Documentare PROMPTS.md:
   - Creează sau actualizează fișierul PROMPTS.md la rădăcina proiectului.
   - Documentează această iterație conform cerințelor temei:
     * Prompt-ul rulat.
     * Skill-ul executat (efcore-sqlite-repositories).
     * Observații / dificultăți întâmpinate la generare.
     * Ce regulă din SKILL.md a fost aplicată sau rafinată pentru a asigura rularea corectă.
     * Rezultatul final.

5. Verificare:
   - Rulează dotnet build și dotnet test. Toate testele trebuie să treacă (0 errors, 0 failures).
   - Nu rula comenzi git de commit sau push; raportează doar fișierele create/modificate.
```

### 2. Skill Executat
- **Skill**: `efcore-sqlite-repositories`
- **Fișier definiție**: `.claude/skills/efcore-sqlite-repositories/SKILL.md`

### 3. Observații și Dificultăți Întâmpinate
1. **Semnăturile sincrone ale `IStockRepository` vs. `Task<Result>`**:
   Spre deosebire de celelalte repository-uri din aplicație (`SqliteMenuItemRepository`, `SqliteOrderRepository` etc.) care sunt asincrone și returnează `Task<Result>`, `IStockRepository` expune exclusiv metode sincrone (`int GetStock`, `void SetStock`, `bool TryDeductStock`, `decimal GetPrice`, `void SetPrice`, dicționare snapshot etc.).
   - Pentru a nu încălca regula de aur (integritatea Domain-ului și a contractelor existente), `SqliteStockRepository` a implementat fidel metodele sincrone pe `AppDbContext`.
   - Erorile cauzate de argumente invalide (valori negative pentru stoc sau preț) sunt validate aruncând `ArgumentOutOfRangeException`, respectând comportamentul așteptat de apelatori și de teste.
   - În cazul `TryDeductStock`, dacă stocul este insuficient sau dacă apare o problemă la scriere, metoda returnează `false` în mod controlat.
2. **Modelarea stocului fără o entitate dedicată în Domain**:
   În `Domain`, stocul este reprezentat prin perechi `(Ingredient, int quantity)` și `(Ingredient, decimal price)`. Pentru persistența în SQLite, a fost creată entitatea `Infrastructure/StockItem.cs` cu cheie primară pe `Ingredient` (stocat ca `string`), cantitate și preț.
3. **Popularea inițială a datelor (Data Seeding)**:
   Pentru ca testele de integrare și rularea aplicației să aibă disponibile aceleași stocuri și prețuri inițiale precum vechiul `InMemoryStockRepository`, au fost configurate date inițiale prin `builder.HasData(...)` în `StockItemConfiguration.cs` pentru toate cele 12 ingrediente (`Potato`, `Bread`, `Ketchup`, `Mayo`, `Chicken`, `Cheese`, `Lettuce`, `Tomato`, `Bun`, `BeefPatty`, `Egg`, `Rice`). La apelul `EnsureCreated()`, tabela este populată automat.
4. **Izolarea proiectului de teste**:
   Fiind un proiect Web SDK la rădăcină, `.csproj`-ul principal includea automat prin globbing fișierele `.cs` din subdirectorul `tests/`. S-a adăugat o excludere chirurgicală `<DefaultItemExcludes>$(DefaultItemExcludes);tests/**</DefaultItemExcludes>` în `dotnet-campus-canteen.csproj`, iar proiectul `tests/dotnet-campus-canteen.Tests/dotnet-campus-canteen.Tests.csproj` a fost inclus în soluția `dotnet-campus-canteen.slnx`.

### 4. Reguli din `SKILL.md` Aplicate și Rafinate
- **Regula 1 (Interface & Domain Fidelity)**: `Domain/Stocks/IStockRepository.cs` și fișierele din `Domain/**` și `Features/**` au rămas complet neatinse (`git diff -- Domain Features` este gol).
- **Regula 2 (Folder Structure & Naming)**: Entitatea este în `Infrastructure/StockItem.cs`, configurarea în `Infrastructure/Configurations/StockItemConfiguration.cs`, iar repository-ul în `Infrastructure/SqliteStockRepository.cs`.
- **Regula 3 & 9 (Scoped Lifetime Registration)**: În `Infrastructure/DatabaseExtensions.cs`, înregistrarea a fost migrată de la `AddSingleton<IStockRepository, InMemoryStockRepository>()` la `services.AddScoped<IStockRepository, SqliteStockRepository>()`.
- **Regula 16 (Synchronous Repositories)**: Implementarea gestionării operațiilor sincrone cu `lock (_lock)` pentru protecție la concurență și validarea fidelă a contractului `IStockRepository`.
- **Regula 20-22 (Fluent API Configuration)**: Configurare `IEntityTypeConfiguration<StockItem>`, mapare tabelă `Stocks`, cheie primară, conversie enum `HasConversion<string>()`, precizie `HasPrecision(18, 2)` și date inițiale prin `HasData`.

### 5. Rezultat Final
- **Compilare (`dotnet build`)**: Succes complet, 0 erori, 0 avertismente pe întreg repository-ul.
- **Testare (`dotnet test`)**: 15 teste unitare/de persistență executate în `tests/dotnet-campus-canteen.Tests/SqliteStockRepositoryTests.cs` împotriva unei baze de date SQLite reale in-memory (`:memory:`), toate trecute cu succes (Passed: 15, Failed: 0).
- **Fișiere șterse**: `Infrastructure/InMemoryStockRepository.cs` a fost înlăturat definitiv.
- **Integritate**: Niciun handler, slice sau entitate/interfață din `Domain` nu a suferit modificări.
