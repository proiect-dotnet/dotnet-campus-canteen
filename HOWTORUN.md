# How To Run

## Quick start

```bash
git clone <repo>
cd dotnet-campus-canteen
dotnet run            # API on http://localhost:5119 (Swagger at /swagger)
```

Frontend:

```bash
cd web
npm install
npm run dev
```

First run / after a schema change, recreate the DB:

```bash
dotnet run -- --recreate-db     # drop, migrate, reseed demo data
dotnet run -- --fresh-db        # drop, migrate, no seed data
```

## Docker

```bash
docker build -t campus-canteen .
docker run -p 10000:10000 campus-canteen   # http://localhost:10000
```

## Auth (Keycloak, local only)

```bash
docker compose up -d        # Keycloak + its Postgres on :8080 (admin/admin)
```

Seed users: `student1/student1` (student), `kitchen1/kitchen1` (kitchen-staff).
Log in via Swagger's **Authorize** button, or grab a token:

```bash
curl -s -d client_id=campus-canteen-api -d username=student1 -d password=student1 \
  -d grant_type=password \
  http://localhost:8080/realms/campus-canteen/protocol/openid-connect/token
```

## Payments

Default is a **Fake** provider — `dotnet run` needs no keys; card orders auto-confirm in demo mode.

For real **Stripe test mode**, the easy path:

```bash
dotnet user-secrets set "Payments:Stripe:SecretKey" "sk_test_..."   # your secret key
echo 'VITE_STRIPE_PUBLISHABLE_KEY=pk_test_...' >> web/.env.local     # your publishable key
brew install stripe/stripe-cli/stripe && stripe login               # one-time

./dotnet_run_with_stripe.sh    # toggles provider to Stripe, forwards webhooks, restores on exit
```

Test card `4242 4242 4242 4242`. Apple/Google Pay need HTTPS, so they don't show on localhost.

## Currency

RON is canonical; EUR is a display conversion. `GET /api/v1/exchange-rate` serves a rate polled
daily from Frankfurter (cached in SQLite, falls back to `5.0`). Disable the poller with
`ExchangeRate__RefreshEnabled=false`.

## Real-time notifications (optional)

Off by default. Start the broker and enable it:

```bash
docker compose up -d rabbitmq
RabbitMq__Enabled=true dotnet run
```

## Tests

```bash
dotnet test --filter "FullyQualifiedName!~Forecasting&FullyQualifiedName!~MenuSuggestions"
```

(The Forecasting/MenuSuggestions suites need ML.NET native binaries absent on macOS-arm — filter them out locally, run them on Linux CI.)

## More detail

- Keycloak realm, Swagger auth, token flows → see `docs/` and `keycloak/`.
- Outbox → RabbitMQ → SignalR pipeline, config keys, observability → `docs/`.
- Deploy to Render (Docker env, `recreate-db=true`, persistent disk) → repo wiki.
