// Ecranul de plată cu cardul pentru o comandă în stare AwaitingPayment.
//
// Două căi, în funcție de ce întoarce backend-ul la crearea comenzii:
//  (a) client secret real (provider Stripe) → randăm Stripe Payment Element și confirmăm cu
//      Stripe.js. NU chemăm endpoint-ul confirm: webhook-ul backend-ului mută comanda în Placed
//      după ce Stripe confirmă. După confirmarea din browser, interogăm comanda până ajunge Placed.
//  (b) fără client secret (provider Fake / demo) → un buton „simulează plata (demo)" care cheamă
//      api.student.confirmPayment(orderId), apoi interogăm până la Placed.
//
// Payment Element oferă automat Apple Pay / Google Pay unde browserul și domeniul le suportă;
// altfel arată doar câmpurile de card (degradare grațioasă, fără cod în plus).
import { ArrowLeft } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Elements, PaymentElement, useElements, useStripe } from "@stripe/react-stripe-js";
import { Link, useLocation, useNavigate, useParams } from "react-router-dom";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { getStripe } from "../../api/stripe";
import { type Currency, type CreateOrderResult } from "../../api/types";
import { ErrorState, ListSkeleton, Loading, Notice } from "../../components/States";
import { useDisplaySettings, useMoney } from "../../i18n/DisplaySettings";
import { useAsync } from "../../lib/useAsync";
import { useAwaitOrderPlaced, type AwaitOutcome } from "./useAwaitOrderPlaced";

/** Amount in the order's own currency, plus an optional "EUR is estimated" hint. */
interface Amount {
  value: number;
  currency: Currency;
}

/** Datele de plată: din starea de navigare (imediat după creare) sau reconstruite din comandă. */
interface PaymentContext {
  clientSecret: string | null;
  amount: Amount | null;
}

/**
 * Mesajul pentru un rezultat negativ (anulare sau timeout). Succesul e tratat separat (Notice de
 * succes + navigare), ca să fie clar și fără echivoc. Nicio cale NU rămâne pe spinner la infinit.
 */
function failureMessage(t: (k: string) => string, outcome: Exclude<AwaitOutcome, "placed">): string {
  return outcome === "cancelled" ? t("checkout.canceled") : t("checkout.couldNotConfirm");
}

export function PaymentPage() {
  const { id = "" } = useParams();
  const location = useLocation();
  const created = (location.state as { created?: CreateOrderResult } | null)?.created ?? null;

  // La navigarea directă din StudentMenu avem deja rezultatul creării (cu secretul); la reload sau
  // acces direct îl luăm din comandă (fără secret: secretul nu se mai întoarce de la GET).
  const ctx = useAsync<PaymentContext>(async () => {
    if (created && created.id === id) {
      return { clientSecret: created.paymentClientSecret, amount: created.total };
    }
    const order = await api.student.order(id);
    return { clientSecret: null, amount: order.total };
  }, [id]);

  const { t } = useTranslation();

  const back = (
    <p className="eyebrow">
      <Link to={`/student/comanda/${id}`} className="link link--icon">
        <ArrowLeft size={16} aria-hidden="true" /> {t("checkout.backToOrder")}
      </Link>
    </p>
  );

  if (ctx.state.kind === "loading")
    return (
      <section className="narrow">
        {back}
        <ListSkeleton rows={2} label={t("checkout.loadingOrder")} />
      </section>
    );
  if (ctx.state.kind === "error")
    return (
      <section className="narrow">
        {back}
        <ErrorState error={ctx.state.error} onRetry={ctx.reload} />
      </section>
    );

  const { clientSecret, amount } = ctx.state.data;
  const stripePromise = clientSecret ? getStripe() : null;

  return (
    <section className="narrow">
      {back}
      <h1 className="h1">{t("checkout.title")}</h1>
      <PaymentAmount amount={amount} />

      {clientSecret ? (
        stripePromise ? (
          <Elements stripe={stripePromise} options={{ clientSecret }}>
            <StripeCardForm orderId={id} amount={amount} />
          </Elements>
        ) : (
          // Secret real dar lipsește cheia publicabilă: nu putem iniția Stripe.js în browser.
          // Arătăm mesajul + opțiunea de a renunța la comandă, ca studentul să nu rămână blocat.
          <div className="panel pay-panel">
            <Notice tone="error">{t("checkout.stripeMissingKey")}</Notice>
            <PaymentActions orderId={id} disabled={false} />
          </div>
        )
      ) : (
        <SimulatePayment orderId={id} />
      )}
    </section>
  );
}

/** Suma de plată + indiciu „EUR orientativ" când cursul nu e live. */
function PaymentAmount({ amount }: { amount: Amount | null }) {
  const { t } = useTranslation();
  const money = useMoney();
  const { currency, rateSource } = useDisplaySettings();
  if (!amount) return null;
  const showEurHint = currency === "EUR" && rateSource !== "Live";
  return (
    <div className="pay-amount">
      <span className="pay-amount__label">{t("checkout.amountToPay")}</span>
      <span className="pay-amount__value num">{money(amount.value, amount.currency)}</span>
      {showEurHint && (
        <span className="hint">{t("checkout.estimatedEurHint", { source: rateSource ?? "Fallback" })}</span>
      )}
    </div>
  );
}

/** Formularul Stripe (în interiorul <Elements>). Confirmă plata, apoi așteaptă confirmarea (live + polling). */
function StripeCardForm({ orderId, amount }: { orderId: string; amount: Amount | null }) {
  const { t } = useTranslation();
  const money = useMoney();
  const navigate = useNavigate();
  const stripe = useStripe();
  const elements = useElements();
  const { start, cancel } = useAwaitOrderPlaced();
  const [phase, setPhase] = useState<"idle" | "confirming" | "polling" | "success">("idle");
  const [error, setError] = useState<string | null>(null);
  const successTimer = useRef<number | undefined>(undefined);
  useEffect(() => () => window.clearTimeout(successTimer.current), []);

  const busy = phase === "confirming" || phase === "polling" || phase === "success";

  async function pay() {
    if (!stripe || !elements) return;
    setError(null);
    setPhase("confirming");

    // Pornim DEOPOTRIVĂ confirmarea Stripe (care declanșează plata) ȘI așteptarea ca backend-ul
    // să ducă comanda în Placed (prin webhook). Rulează în PARALEL, nu secvențial: în unele
    // browsere (ex. Firefox cu Enhanced Tracking Protection) iframe-ul de verificare/3DS al lui
    // Stripe e partiționat, iar promisiunea stripe.confirmPayment pe cazul de SUCCES poate să nu
    // se rezolve niciodată — deși plata chiar reușește și webhook-ul confirmă comanda. Sursa de
    // adevăr e statusul comenzii, nu promisiunea din browser. De aceea nu mai așteptăm
    // confirmPayment înainte de polling; pornim polling-ul imediat și câștigă primul semnal.
    const confirmPromise = stripe
      .confirmPayment({
        elements,
        confirmParams: { return_url: `${window.location.origin}/student/comanda/${orderId}` },
        redirect: "if_required",
      })
      .catch((e) => ({ error: { message: (e as Error)?.message } }));

    setPhase("polling");
    // Surface immediate Stripe browser/card errors right away instead of waiting 60s for polling
    // to time out, while still ignoring error-free resolution (or Firefox ETP hangs) so order
    // confirmation via SignalR / polling remains the source of truth for success.
    const first = await Promise.race([
      start(orderId).then((outcome) => ({ kind: "outcome" as const, outcome })),
      confirmPromise.then((res) =>
        res?.error
          ? { kind: "stripeError" as const, message: res.error.message }
          : new Promise<never>(() => {}),
      ),
    ]);

    if (first.kind === "stripeError") {
      cancel();
      setError(first.message ?? t("checkout.failed"));
      setPhase("idle");
      return;
    }

    const { outcome } = first;
    if (outcome === "placed") {
      // Succes fără echivoc: afișăm întâi un Notice de succes, apoi navigăm la comandă.
      setError(null);
      setPhase("success");
      successTimer.current = window.setTimeout(
        () => navigate(`/student/comanda/${orderId}`, { state: { justPaid: true } }),
        900,
      );
      return;
    }
    // Comanda nu a ajuns Placed în fereastra de așteptare. Dacă Stripe a raportat deja o eroare
    // (ex. card refuzat), o preferăm; altfel afișăm mesajul de anulare/timeout.
    const result = await confirmPromise;
    setError(result?.error?.message ?? failureMessage(t, outcome));
    setPhase("idle");
  }

  return (
    <div className="panel pay-panel">
      {phase === "success" && <Notice tone="success">{t("checkout.paymentConfirmed")}</Notice>}
      {error && <Notice tone="error">{error}</Notice>}
      <PaymentElement />
      <p className="hint">{t("checkout.blockerHint")}</p>
      {phase === "polling" ? (
        <Loading label={t("checkout.waitingConfirm")} />
      ) : phase === "success" ? (
        <Loading label={t("checkout.paymentConfirmed")} />
      ) : (
        <button type="button" className="btn btn--primary" onClick={pay} disabled={!stripe || !elements || busy}>
          {phase === "confirming"
            ? t("checkout.paying")
            : t("checkout.pay", { amount: amount ? money(amount.value, amount.currency) : "" }).trim()}
        </button>
      )}
      <PaymentActions orderId={orderId} disabled={busy} />
    </div>
  );
}

/** Calea demo (provider Fake, fără secret): simulează plata chemând endpoint-ul confirm. */
function SimulatePayment({ orderId }: { orderId: string }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { start } = useAwaitOrderPlaced();
  const [phase, setPhase] = useState<"idle" | "confirming" | "polling" | "success">("idle");
  const [error, setError] = useState<string | null>(null);
  const successTimer = useRef<number | undefined>(undefined);
  useEffect(() => () => window.clearTimeout(successTimer.current), []);
  const busy = phase === "confirming" || phase === "polling" || phase === "success";

  async function simulate() {
    setError(null);
    setPhase("confirming");
    try {
      await api.student.confirmPayment(orderId);
    } catch (err) {
      setError(errorMessage(err));
      setPhase("idle");
      return;
    }
    // La fel ca la Stripe: așteptăm confirmarea prin evenimentul live sau prin polling-ul de rezervă.
    setPhase("polling");
    const outcome = await start(orderId);
    if (outcome === "placed") {
      setError(null);
      setPhase("success");
      successTimer.current = window.setTimeout(
        () => navigate(`/student/comanda/${orderId}`, { state: { justPaid: true } }),
        900,
      );
    } else {
      setError(failureMessage(t, outcome));
      setPhase("idle");
    }
  }

  return (
    <div className="panel pay-panel">
      <Notice tone="warning">{t("checkout.simulateHint")}</Notice>
      {phase === "success" && <Notice tone="success">{t("checkout.paymentConfirmed")}</Notice>}
      {error && <Notice tone="error">{error}</Notice>}
      <h2 className="h3">{t("checkout.simulateTitle")}</h2>
      {phase === "polling" ? (
        <Loading label={t("checkout.waitingConfirm")} />
      ) : phase === "success" ? (
        <Loading label={t("checkout.paymentConfirmed")} />
      ) : (
        <button type="button" className="btn btn--primary" onClick={simulate} disabled={busy}>
          {phase === "confirming" ? t("checkout.simulating") : t("checkout.simulate")}
        </button>
      )}
      <PaymentActions orderId={orderId} disabled={busy} />
    </div>
  );
}

/** Acțiuni comune sub formularul de plată: renunță la comandă (anulare) sau întoarce-te la comandă. */
function PaymentActions({ orderId, disabled }: { orderId: string; disabled: boolean }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [abandoning, setAbandoning] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const abandon = useCallback(async () => {
    setError(null);
    setAbandoning(true);
    try {
      // Endpoint-ul de anulare acceptă acum și AwaitingPayment; comanda devine Cancelled.
      await api.student.cancel(orderId);
      navigate(`/student/comanda/${orderId}`, { state: { justAbandoned: true } });
    } catch (err) {
      setError(errorMessage(err, "cancelOrder"));
      setAbandoning(false);
    }
  }, [navigate, orderId]);

  return (
    <div className="pay-panel__actions">
      {error && <Notice tone="error">{error}</Notice>}
      <button type="button" className="link link--danger" onClick={abandon} disabled={disabled || abandoning}>
        {abandoning ? t("checkout.abandoning") : t("checkout.abandon")}
      </button>
    </div>
  );
}
