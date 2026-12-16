#!/usr/bin/env bash
#
# dotnet_run_with_stripe.sh
#
# Starts `stripe listen` (forwarding Stripe webhooks to the local API) and then runs
# the backend, so you don't have to juggle two terminals. The webhook forwarder is
# started in the background; when you stop the app (Ctrl-C) the forwarder is stopped too.
#
# Prerequisites (one-time):
#   - Stripe CLI installed and logged in:   brew install stripe/stripe-cli/stripe && stripe login
#   - Secret key set (not in git):          dotnet user-secrets set "Payments:Stripe:SecretKey" "sk_test_..."
#   - Publishable key for the frontend:     web/.env.local -> VITE_STRIPE_PUBLISHABLE_KEY=pk_test_...
#
# This script toggles Payments:Provider to "Stripe" in user-secrets for the duration of
# the run, and restores whatever it was before (an explicit value, or removed entirely so
# the app falls back to its "Fake" default) when you stop the app. So you never have to
# flip the provider yourself, and you're never left stuck on Stripe after the demo.
#
# The webhook signing secret is read automatically from `stripe listen` and exported as
# Payments__Stripe__WebhookSecret for this run, so you do NOT have to copy the whsec_...
# value yourself. (Env var config overrides user-secrets for this process only.)
#
# Usage:
#   ./dotnet_run_with_stripe.sh                 # run the API with Stripe webhooks forwarded
#   ./dotnet_run_with_stripe.sh --recreate-db   # any extra args are passed through to `dotnet run`
#
set -euo pipefail

# Resolve the script's own directory so it works regardless of the caller's cwd.
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

# Local API URL + webhook path. Matches Properties/launchSettings.json (http profile).
API_URL="${API_URL:-http://localhost:5119}"
WEBHOOK_PATH="/api/v1/payments/stripe/webhook"
FORWARD_URL="${API_URL}${WEBHOOK_PATH}"

# The main project that owns the user-secrets store and that `dotnet run` builds. Passing it
# explicitly to `dotnet user-secrets --project` makes the script work from any cwd and avoids
# ambiguity when the repo root holds a .slnx + several projects.
PROJECT="${PROJECT:-$SCRIPT_DIR/dotnet-campus-canteen.csproj}"

# The events our webhook handles. Newer Stripe CLIs require an explicit event selection
# (--events / --all-snapshot / --all-thin); we forward only the payment-intent events the
# app maps to ConfirmPayment / FailPayment. Override with STRIPE_EVENTS=... if needed.
STRIPE_EVENTS="${STRIPE_EVENTS:-payment_intent.succeeded,payment_intent.payment_failed,payment_intent.canceled}"

# Temp file to capture `stripe listen` output while we wait for the signing secret.
STRIPE_LOG="$(mktemp -t stripe_listen.XXXXXX)"
STRIPE_PID=""

# Provider-toggle state, captured before we change anything so cleanup can restore it.
# PROVIDER_CAPTURED guards against restoring before we've read the original value.
PROVIDER_CAPTURED=0
ORIGINAL_PROVIDER=""        # the prior Payments:Provider value, empty if it was unset
PROVIDER_WAS_SET=0          # 1 if a Payments:Provider user-secret existed before this run

restore_provider() {
  # Put Payments:Provider back exactly as we found it: re-set the prior value, or remove
  # the key if it wasn't set before (so the app returns to its "Fake" default).
  [[ "$PROVIDER_CAPTURED" -eq 1 ]] || return 0
  if [[ "$PROVIDER_WAS_SET" -eq 1 ]]; then
    echo "Restoring Payments:Provider to \"${ORIGINAL_PROVIDER}\"."
    dotnet user-secrets set "Payments:Provider" "$ORIGINAL_PROVIDER" --project "$PROJECT" >/dev/null 2>&1 || \
      echo "Warning: failed to restore Payments:Provider to \"${ORIGINAL_PROVIDER}\"." >&2
  else
    echo "Restoring Payments:Provider to its default (removing the override)."
    dotnet user-secrets remove "Payments:Provider" --project "$PROJECT" >/dev/null 2>&1 || true
  fi
}

cleanup() {
  # Stop the forwarder, restore the provider, and remove the temp log on exit (normal or Ctrl-C).
  if [[ -n "$STRIPE_PID" ]] && kill -0 "$STRIPE_PID" 2>/dev/null; then
    echo ""
    echo "Stopping stripe listen (pid $STRIPE_PID)..."
    kill "$STRIPE_PID" 2>/dev/null || true
    wait "$STRIPE_PID" 2>/dev/null || true
  fi
  restore_provider
  rm -f "$STRIPE_LOG"
}
trap cleanup EXIT INT TERM

# --- Preconditions -----------------------------------------------------------

if ! command -v stripe >/dev/null 2>&1; then
  echo "Error: the Stripe CLI is not installed or not on PATH." >&2
  echo "Install it with:  brew install stripe/stripe-cli/stripe  (then: stripe login)" >&2
  exit 1
fi

if ! command -v dotnet >/dev/null 2>&1; then
  echo "Error: the .NET SDK (dotnet) is not installed or not on PATH." >&2
  exit 1
fi

# --- Toggle the payment provider to Stripe (restored on exit) ----------------

# Capture the current Payments:Provider user-secret so cleanup can restore it. We grab it
# from `dotnet user-secrets list` (key = value lines). If the key is absent, PROVIDER_WAS_SET
# stays 0 and cleanup will remove our override, returning the app to its "Fake" default.
CURRENT_SECRETS="$(dotnet user-secrets list --project "$PROJECT" 2>/dev/null || true)"
if PROVIDER_LINE="$(printf '%s\n' "$CURRENT_SECRETS" | grep -E '^Payments:Provider = ' || true)"; [[ -n "$PROVIDER_LINE" ]]; then
  ORIGINAL_PROVIDER="${PROVIDER_LINE#Payments:Provider = }"
  PROVIDER_WAS_SET=1
fi
PROVIDER_CAPTURED=1

echo "Setting Payments:Provider = \"Stripe\" for this run."
if ! dotnet user-secrets set "Payments:Provider" "Stripe" --project "$PROJECT" >/dev/null 2>&1; then
  echo "Error: failed to set Payments:Provider. Is this a .NET project with user-secrets initialized?" >&2
  echo "Run once:  dotnet user-secrets init --project \"$PROJECT\"" >&2
  exit 1
fi

# --- Start the webhook forwarder ---------------------------------------------

echo "Starting stripe listen -> ${FORWARD_URL}"
echo "  forwarding events: ${STRIPE_EVENTS}"
# --print-secret prints only the whsec_... and exits; we use `stripe listen` streaming
# instead so forwarding stays active, and we scrape the secret from its startup output.
stripe listen --events "$STRIPE_EVENTS" --forward-to "$FORWARD_URL" > "$STRIPE_LOG" 2>&1 &
STRIPE_PID=$!

# Wait (up to ~30s) for the signing secret to appear in the output.
WEBHOOK_SECRET=""
for _ in $(seq 1 60); do
  if ! kill -0 "$STRIPE_PID" 2>/dev/null; then
    echo "Error: stripe listen exited early. Output:" >&2
    cat "$STRIPE_LOG" >&2
    echo "Hint: have you run 'stripe login'?" >&2
    exit 1
  fi
  # Match 'whsec_' followed by the secret, regardless of surrounding text.
  WEBHOOK_SECRET="$(grep -oE 'whsec_[A-Za-z0-9]+' "$STRIPE_LOG" | head -n1 || true)"
  if [[ -n "$WEBHOOK_SECRET" ]]; then
    break
  fi
  sleep 0.5
done

if [[ -z "$WEBHOOK_SECRET" ]]; then
  echo "Error: could not read the webhook signing secret from stripe listen within 30s." >&2
  echo "stripe listen output:" >&2
  cat "$STRIPE_LOG" >&2
  exit 1
fi

echo "Webhook forwarder ready (signing secret captured: ${WEBHOOK_SECRET:0:11}...)."

# --- Run the backend ---------------------------------------------------------

# Pass the signing secret to this run via env var (double underscore = config section
# nesting). This overrides any user-secret WebhookSecret for this process only, so the
# secret always matches the running `stripe listen` session.
export Payments__Stripe__WebhookSecret="$WEBHOOK_SECRET"

echo "Starting the API (dotnet run). Press Ctrl-C to stop both the API and stripe listen."
echo "----------------------------------------------------------------------"

# Forward any extra args (e.g. --recreate-db) to dotnet run. The trap stops stripe listen
# when dotnet run exits for any reason.
dotnet run -- "$@"
