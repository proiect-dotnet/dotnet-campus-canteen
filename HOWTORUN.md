# How To Run

Clone the repo with `git clone <repo_ssh/http>`
`dotnet add package Microsoft.EntityFrameworkCore.Sqlite`
`dotnet add package Microsoft.EntityFrameworkCore.Design`
From Project Root, run app with `dotnet run`

## Run with Docker

1. Build the Docker image:
   ```bash
   docker build -t campus-canteen .
   ```

2. Run the container:
   ```bash
   docker run -p 10000:10000 campus-canteen
   ```

3. Open `http://localhost:10000/` (redirects automatically to Swagger UI).

## Deploy to Render

1. Create a new **Web Service** on Render connected to this repository.
2. Select **Docker** as the environment (Render will automatically detect `Dockerfile`).
3. Render automatically injects `PORT=10000` (detected from `EXPOSE 10000` in `Dockerfile`).
4. (Optional) Set environment variable `recreate-db=true` if you want the database to automatically seed with initial data on startup.
5. (Optional) For persistent data across restarts, attach a **Persistent Disk** on Render and set environment variable:
   `ConnectionStrings__DefaultConnection=Data Source=/data/campus_canteen.db` (mount path `/data`).

## Run Keycloak locally

> **Local development only.** The `docker-compose.yaml` at the repo root runs Keycloak and its own Postgres database for local experimentation. It is **not** wired to the ASP.NET app (the app still uses SQLite) and must **not** be deployed anywhere (not on Render, not in any shared environment). The credentials in the compose file are throwaway dev-only values.

> Prerequisite: Docker Desktop (or a Docker daemon) must be running, and port `8080` must be free (if it is taken, stop the other process or remap the port in `docker-compose.yaml`).

1. Start Keycloak + its Postgres database:
   ```bash
   docker compose up -d
   ```

2. Open the admin console at `http://localhost:8080` and sign in with the bootstrap admin credentials:
   - **Username:** `admin`
   - **Password:** `admin`

3. Stop the stack (keeps the Postgres data volume):
   ```bash
   docker compose down
   ```

> **Re-import gotcha.** `start-dev --import-realm` imports a realm only if it does
> **not** already exist in the Keycloak database (IGNORE_EXISTING strategy). Once the
> `campus-canteen` realm has been imported, **editing
> `keycloak/import/campus-canteen-realm.json` and restarting has no effect** — a plain
> `docker compose restart` / `up` will keep the old realm. To pick up changes you must
> wipe the Keycloak Postgres volume and re-import:
> ```bash
> docker compose down -v   # -v removes the keycloak-db-data volume (Keycloak loses all state)
> docker compose up -d     # re-imports the realm JSON fresh
> ```
> `-v` deletes the named volume, so every realm/user/change made in the admin console is
> lost and rebuilt from the JSON. Use it only locally.

### Pre-provisioned realm (declarative import)

On startup Keycloak imports `keycloak/import/campus-canteen-realm.json` (mounted
read-only into the container and loaded via `start-dev --import-realm`), so the
whole identity setup is reproducible with **no manual admin-console clicking**.
The import is idempotent — a realm that already exists in the DB volume is skipped.

The imported realm `campus-canteen` contains:

- **Realm roles:** `student`, `kitchen-staff`.
- **Client `campus-canteen-api`** (public, OpenID Connect):
  - Standard Flow (Authorization Code + PKCE, `S256`) — for Swagger UI login.
  - Direct Access Grants (password grant) — so seed users can fetch tokens via `curl`.
  - Permissive `localhost` redirect URIs / web origins (local dev only).
  - An audience mapper adds `campus-canteen-api` to the access token `aud`, and
    realm roles appear under `realm_access.roles` (Keycloak default).
- **Seed users (dev-only, non-temporary passwords):**

  | Username   | Password   | Realm role      |
  |------------|------------|-----------------|
  | `student1` | `student1` | `student`       |
  | `kitchen1` | `kitchen1` | `kitchen-staff` |

Fetch an access token for a seed user (password grant, public client — no secret):

```bash
curl -s \
  -d "client_id=campus-canteen-api" \
  -d "username=student1" \
  -d "password=student1" \
  -d "grant_type=password" \
  http://localhost:8080/realms/campus-canteen/protocol/openid-connect/token
```

The issued JWT carries `"iss": "http://localhost:8080/realms/campus-canteen"`,
`campus-canteen-api` in `aud`, and the user's role in `realm_access.roles`.

### Log in from Swagger UI ("Authorize" button)

The Swagger UI now exposes an **Authorize** button wired to Keycloak (OAuth2
Authorization Code + PKCE, public client — no secret). This lets you log in as a seed
user in the browser and call the protected `/api/v2` endpoints directly from Swagger.

1. Start Keycloak (`docker compose up -d`) — the realm must be running.
2. Run the API locally: `dotnet run` (Development). It listens on
   `http://localhost:5119` (see `Properties/launchSettings.json`). Under Docker it is
   `http://localhost:10000` instead.
3. Open Swagger UI: `http://localhost:5119/swagger` (or `:10000/swagger` under Docker).
4. Click **Authorize**. Leave the client id as `campus-canteen-api` (prefilled), do not
   enter a client secret, optionally select the `openid` / `profile` scopes, and click
   **Authorize**. You are redirected to the Keycloak login page.
5. Sign in as a seed user:
   - `student1` / `student1` → can call `/api/v2/student/...` and the authenticated
     read-only browsing endpoints.
   - `kitchen1` / `kitchen1` → can call `/api/v2/kitchen/...` (menu management, order
     status changes) and the read-only browsing endpoints.
6. After login, Swagger attaches `Authorization: Bearer <token>` to every "Try it out"
   request against a locked (`🔒`) operation.

> **Local redirect-URI note.** Swagger UI completes the browser login at
> `<app-origin>/swagger/oauth2-redirect.html`, so on the dev port that is
> `http://localhost:5119/swagger/oauth2-redirect.html`. The imported realm's client
> allows the wildcard redirect URI `http://localhost:*` (in addition to the explicit
> `http://localhost:10000/...` entries), so the login round-trip works on **both** the
> `dotnet run` port (5119) and the Docker port (10000) without any realm change. If you
> change the client to a strict redirect-URI list that drops the `http://localhost:*`
> wildcard, add `http://localhost:5119/swagger/oauth2-redirect.html` to the client's
> `redirectUris` and re-import the realm (see the re-import gotcha above).

### Get a token two ways

**(a) Swagger "Authorize" button** — interactive browser login as `student1` or
`kitchen1`, described just above. Best for clicking through the API by hand.

**(b) `curl` password grant** — scriptable, public client (no secret). Swap the username
/ password for `kitchen1` / `kitchen1` to get a kitchen-staff token:

```bash
curl -s \
  -d "client_id=campus-canteen-api" \
  -d "username=student1" \
  -d "password=student1" \
  -d "grant_type=password" \
  http://localhost:8080/realms/campus-canteen/protocol/openid-connect/token
```

Then call a protected v2 endpoint with the returned `access_token`:

```bash
TOKEN=$(curl -s -d "client_id=campus-canteen-api" -d "username=student1" \
  -d "password=student1" -d "grant_type=password" \
  http://localhost:8080/realms/campus-canteen/protocol/openid-connect/token \
  | python3 -c "import sys,json;print(json.load(sys.stdin)['access_token'])")

curl -H "Authorization: Bearer $TOKEN" http://localhost:5119/api/v2/daily-menu
```

Seed users (dev-only, non-temporary passwords): `student1` / `student1` (role
`student`), `kitchen1` / `kitchen1` (role `kitchen-staff`).

Postman Collection > `CampusCanteenAPI.postman_collection.json`

## Real-time order notifications (outbox + RabbitMQ)

Order status changes (confirmed, almost ready, ready, picked up, no-show, cancelled) are
delivered to the owning student in real time over SignalR. Delivery is **durable**: the
event is persisted in the same database transaction as the status change, so it is never
lost if the process crashes or SignalR is briefly unavailable.

### Architecture

```
status transition  ──(same transaction)──►  OutboxMessage row
                                                   │
                        OutboxRelayBackgroundService (polls due rows)
                                                   │ publish (confirmed)
                                   RabbitMQ topic exchange "order.events"
                                                   │ routing key OrderStatusChanged
                                      durable queue "order.events.signalr"
                                                   │
                      OrderEventConsumerBackgroundService (consumes, manual ack)
                                                   │ IHubContext push
                                     SignalR hub  /hubs/orders  (student group)
                                                   │
                                               student client
```

- **Outbox write path:** a transition raises a domain event; `CampusCanteenDbContext`
  drains it into an `OutboxMessages` row inside the same `SaveChanges`/transaction. The DB
  is the durable queue.
- **Relay** (`OutboxRelayBackgroundService`): polls unprocessed rows, publishes each to
  RabbitMQ with publisher confirms, marks the row processed only once confirmed. Failures
  retry with capped exponential backoff; after `Outbox:MaxAttempts` a row is **dead-lettered**
  (marked processed with `LastError` kept, logged at Error) so it is not retried forever.
- **Consumer** (`OrderEventConsumerBackgroundService`): binds a durable queue, consumes with
  manual ack, maps the domain event to the transport DTO, and pushes to the student's SignalR
  group. An unprocessable delivery is nacked without requeue (no poison-message loop).
- **At-least-once + harmless duplicates:** a crash after a confirmed publish but before the
  row is marked processed, or a broker redelivery, can re-send the event. This is safe — each
  payload carries the full current status, so a duplicate push is idempotent on the client.
  No dedup table.
- **Retention** (`OutboxRetentionBackgroundService`): on a timer, deletes processed rows
  (published or dead-lettered) older than `Outbox:RetentionHours`, keeping the table bounded.
  Unprocessed and recent rows are never touched.

### Off by default

The whole pipeline is **off by default** (`RabbitMq:Enabled=false`) and fully disabled in
the test environment (`appsettings.Testing.json` sets `RabbitMq:Enabled=false` and
`Outbox:RelayEnabled/ConsumerEnabled/RetentionEnabled=false`), so the app and the test suite
run with no broker. With the broker off, transitions still persist their outbox rows durably;
they simply wait until the relay is enabled.

### Run it locally

1. Start the broker (dev-only `rabbitmq:3-management` service in `docker-compose.yaml`):
   ```bash
   docker compose up -d rabbitmq
   ```
   Management UI: `http://localhost:15672` (user `guest`, password `guest`). AMQP is on
   `5672`. Watch the `order.events` exchange and the `order.events.signalr` queue there.

2. Enable the pipeline. Either flip the config keys in `appsettings.json` /
   `appsettings.Development.json`, or pass them as environment variables:
   ```bash
   RabbitMq__Enabled=true dotnet run
   ```

   Relevant keys (see `appsettings.json`):

   | Key | Default | Meaning |
   |---|---|---|
   | `RabbitMq:Enabled` | `false` | Master switch for the broker hop. |
   | `RabbitMq:HostName` / `Port` | `localhost` / `5672` | Broker address. |
   | `RabbitMq:UserName` / `Password` | `guest` / `guest` | Dev credentials. |
   | `RabbitMq:Exchange` / `Queue` | `order.events` / `order.events.signalr` | Topology. |
   | `Outbox:RelayEnabled` | `true` | Relay polls and publishes (also gated on `RabbitMq:Enabled`). |
   | `Outbox:ConsumerEnabled` | `true` | Consumer reads the queue and pushes over SignalR. |
   | `Outbox:PollIntervalSeconds` | `5` | How often the relay polls. |
   | `Outbox:BatchSize` | `50` | Rows processed per relay tick. |
   | `Outbox:MaxAttempts` | `8` | Publish attempts before dead-lettering. |
   | `Outbox:BaseBackoffSeconds` / `MaxBackoffSeconds` | `2` / `300` | Capped exponential backoff. |
   | `Outbox:RetentionHours` | `72` | Age after which processed rows are pruned. |
   | `Outbox:RetentionEnabled` | `true` | Master switch for the retention sweep. |
   | `Outbox:RetentionSweepIntervalMinutes` | `60` | How often the sweep runs. |
   | `Outbox:RetentionBatchSize` | `500` | Rows deleted per sweep pass (batched). |

3. A student client connects to the SignalR hub at `/hubs/orders` (e.g.
   `http://localhost:5119/hubs/orders`) with a `student` token; status changes for that
   student arrive on the `OrderStatusChanged` method.

### Observability

The pipeline emits structured logs (one summary line per relay tick:
`Outbox relay published {Count} rows this tick`; the retention sweep logs
`Outbox retention sweep pruned {Count} processed rows`; failures/dead-letters/nacks log at
Warning/Error) and a small set of `System.Diagnostics.Metrics` counters on the meter
`CampusCanteen.Outbox` (`published`, `dead_lettered`, `consumed`, `nacked`, `pruned`) that
any metrics exporter can subscribe to.

### Run the broker-gated end-to-end test

The outbox→RabbitMQ→SignalR round-trip is covered by a broker-gated integration test. It is
skipped unless `RABBITMQ_TEST=1` is set, so the normal suite never needs a broker:

```bash
docker compose up -d rabbitmq
RABBITMQ_TEST=1 dotnet test dotnet-campus-canteen.IntegrationTests \
  --filter FullyQualifiedName~OutboxRabbitMqRelayTests
```

## Payments: Fake provider (default) vs Stripe test mode

The app ships with a **Fake** payment provider, so a plain `dotnet run` needs **no keys**:

- `Payments:Provider` defaults to `"Fake"`. A card order auto-confirms through the same
  `AwaitingPayment → Placed` path a real provider would drive, with no outbound call. The web
  checkout's card screen works in this demo mode too.

To enable **Stripe test mode**:

1. Set the provider and your Stripe **test** keys (environment variables or `appsettings`):
   ```bash
   Payments__Provider=Stripe \
   Payments__Stripe__SecretKey=sk_test_... \
   Payments__Stripe__WebhookSecret=whsec_... \
   Payments__Stripe__PublishableKey=pk_test_... \
   dotnet run
   ```
2. In the web app, set `VITE_STRIPE_PUBLISHABLE_KEY=pk_test_...` in `web/.env.local` (see
   `web/.env.example`), then rebuild/restart the dev server.
3. Forward webhook events to your local API with the Stripe CLI, and use the signing secret it
   prints as `Payments__Stripe__WebhookSecret`:
   ```bash
   stripe listen --forward-to http://localhost:5119/api/v1/payments/stripe/webhook
   # (under Docker: http://localhost:10000/api/v1/payments/stripe/webhook)
   ```
   The webhook endpoint is anonymous but **signature-verified** and idempotent; an event without
   a valid `Stripe-Signature` returns `400`.

> **Apple Pay / Google Pay** wallet buttons require a trusted (HTTPS) origin and do not appear on
> `http://localhost`. Card entry still works there; wallet buttons show once the app is served
> over HTTPS on a real domain.

## Exchange-rate poller (RON → EUR display rate)

The EUR display rate is polled daily from Frankfurter (free, no key) and cached in SQLite;
`GET /api/v1/exchange-rate` serves it, falling back to a fixed `5.0` when none is cached.

- **Enable / disable** via `ExchangeRate:RefreshEnabled` (and `RefreshIntervalHours`, default
  `24`). The poller is **off in the `Testing` environment**.
  ```bash
  ExchangeRate__RefreshEnabled=false dotnet run   # serve only the cached/fallback rate
  ```

## Database migrations and the --recreate-db / --fresh-db flags

The EF Core migration chain, in order:

```
InitialCreate
AddConcurrencyTokens
AddOutboxMessages
AddOfferClaims
AddOrderFeedbackAndMenuEnhancements
RemoveRedundantPrimaryKeyIndexes
AddOrderPaymentMethod
AddExchangeRateCache
AddPayments
AddAppSettings
```

An existing `campus_canteen.db` created before a schema change fails with errors like
`no such column: ...`. Recreate it:

- `--recreate-db` (or the Render env var `recreate-db=true`) drops and recreates the schema and
  reseeds initial data on startup.
- `--fresh-db` recreates the schema without the demo seed data.

Check that the model and the migration snapshot agree (should print nothing / exit clean):

```bash
dotnet ef migrations has-pending-model-changes
```

## Running the full test suite on macOS (ML.NET filter)

The **Forecasting** and **MenuSuggestions** suites use ML.NET native binaries that are not
available on macOS-arm, so they fail there for lack of native support, not because of a code
problem. Filter them out to run everything else:

```bash
dotnet test --filter "FullyQualifiedName!~Forecasting&FullyQualifiedName!~MenuSuggestions"
```

Do not try to "fix" those tests on macOS-arm; run them on a platform with the native ML.NET
runtime (e.g. the CI Linux image).
