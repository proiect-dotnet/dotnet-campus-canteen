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
