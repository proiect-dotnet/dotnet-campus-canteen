# Campus Canteen

## Functionalities

### Student Functionalities

- Student can view the daily menu
- A Student can order food ( He can also cancel it)
  - A student can't cancel an order after `10:00AM`
- Student can choose pickup window 
  - Each 15min pickup window accepts at most N order
- Student can check order status
- Orders close at `10:00AM`
- If 2 Students order the last portion at the same time, only one gets the order, the other gets rejected
- If order does not get picked up, it gets marked as `NoShow` (+ Student penalty?)

```
*Order Statuses*
+--Preparing
|
+--Done / Ready for pickup
      +               +
      |               |
      +               +
   Picked Up       No Show
```

### Kitchen Staff Functionalities

- Creates / Publishes / Updates daily menu
- View order / Update order status
- View daily reports / statistics
- View demand forecast
- View / Update current stocks

## Modules

 1. Data Base Modelling
 2. Kitchen Staff Backend Logic
 3. Student Backend Logic
 4. AI / ML / Demand Forecasting
 5. Testing
 6. Frontend

## Basic Flow Diagram (Claudiu has been used)

![Diagram](https://myimgs.org/storage/images/58464/Screenshot2026-10-13220746.png)


## Running Tests

```bash
# Run all tests
dotnet test --nologo -v minimal

# Run with detailed output
dotnet test --logger "console;verbosity=normal"

# Run tests with code coverage report
dotnet test --collect:"XPlat Code Coverage"
reportgenerator -reports:"**/coverage.cobertura.xml" -targetdir:"coveragereport" -reporttypes:Html
```
