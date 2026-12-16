// Detectează confirmarea unei comenzi aflate în plată, combinând DOUĂ semnale:
//  (1) live: mesajul SignalR „OrderStatusChanged" de pe /hubs/orders — reacționează instant la
//      confirmarea venită prin webhook (fără să aștepte următoarea interogare);
//  (2) interogare periodică (pollOutcome) ca rezervă, când evenimentul nu ajunge (ex. RabbitMQ oprit).
//
// Abonarea live e ÎNTOTDEAUNA activă cât timp ecranul de plată e montat: așa conexiunea la hub e
// deschisă și handler-ul e atașat ÎNAINTE (sau independent) de `start()`, deci un webhook care
// sosește imediat după „Plătește" nu se mai pierde. Handler-ul reacționează doar prin refs
// (`waitingRef` + `orderIdRef`), nu printr-un flag de STATE care s-ar aplica abia la următoarea
// randare. Primul semnal care ajunge câștigă; al doilea devine no-op (flag `settled`), deci nu se
// navighează de două ori. Totul se oprește curat la demontare (mounted ref + dezabonarea din
// useLiveEvent).
import { useCallback, useEffect, useRef } from "react";
import { api } from "../../api/client";
import { OrderStatus } from "../../api/types";
import { ORDERS_HUB, useLiveEvent } from "../../realtime/realtime";

/**
 * Forma mesajului SignalR „OrderStatusChanged" (OrderStatusChangedNotification din backend,
 * serializat camelCase). Ne interesează doar `orderId` și `status`.
 */
interface OrderStatusChangedPayload {
  orderId: string;
  status: OrderStatus;
}

const POLL_INTERVAL_MS = 1500;
const POLL_TIMEOUT_MS = 60_000;

/** Rezultatul așteptării: a ajuns Placed, a fost anulată, sau a expirat fără confirmare. */
export type AwaitOutcome = "placed" | "cancelled" | "timeout";

/** Mapează statusul comenzii la un rezultat definitiv, sau null dacă încă e în așteptare. */
function outcomeForStatus(status: OrderStatus): Exclude<AwaitOutcome, "timeout"> | null {
  if (status === OrderStatus.Placed) return "placed";
  if (status === OrderStatus.Cancelled) return "cancelled";
  return null;
}

/**
 * Interoghează comanda până devine Placed/Cancelled sau până la timeout. La timeout face O
 * ULTIMĂ verificare autoritară: dacă între timp comanda a devenit Placed/Cancelled (webhook
 * întârziat), întoarce rezultatul real, nu „timeout". Așa o plasare târzie se rezolvă ca succes.
 */
async function pollOutcome(orderId: string, isCancelled: () => boolean): Promise<AwaitOutcome> {
  const deadline = Date.now() + POLL_TIMEOUT_MS;
  while (Date.now() < deadline && !isCancelled()) {
    try {
      const order = await api.student.order(orderId);
      const outcome = outcomeForStatus(order.status);
      if (outcome) return outcome;
    } catch {
      // O eroare punctuală de rețea nu oprește interogarea; reîncercăm până la timeout.
    }
    await new Promise((resolve) => setTimeout(resolve, POLL_INTERVAL_MS));
  }
  if (isCancelled()) return "timeout";
  // Ultima verificare înainte de a declara „timeout": prinde un webhook/o plasare întârziată.
  try {
    const order = await api.student.order(orderId);
    return outcomeForStatus(order.status) ?? "timeout";
  } catch {
    return "timeout";
  }
}

/**
 * Întoarce `start(orderId)`: pornește așteptarea confirmării (live + polling) și rezolvă O SINGURĂ
 * dată, cu primul semnal care sosește. Abonarea live rămâne mereu activă (conexiunea la hub e
 * deschisă cât timp ecranul e montat); `waitingRef` controlează dacă handler-ul live reacționează.
 */
export function useAwaitOrderPlaced() {
  const orderIdRef = useRef<string | null>(null);
  const waitingRef = useRef(false);
  const settledRef = useRef(false);
  const resolveRef = useRef<((o: AwaitOutcome) => void) | null>(null);
  const mounted = useRef(true);

  useEffect(() => {
    // React StrictMode runs effect setup -> cleanup -> setup on mount in dev; restoring true
    // here prevents `mounted.current` from staying permanently false after the simulated unmount.
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  // Rezolvă o singură dată: primul semnal câștigă, restul sunt no-op.
  const settle = useCallback((outcome: AwaitOutcome) => {
    if (settledRef.current) return;
    settledRef.current = true;
    waitingRef.current = false;
    const resolve = resolveRef.current;
    resolveRef.current = null;
    resolve?.(outcome);
  }, []);

  // Stops an in-flight poll/listener silently when the caller aborts (e.g. Stripe rejected in the browser).
  const cancel = useCallback(() => {
    settledRef.current = true;
    waitingRef.current = false;
    resolveRef.current = null;
  }, []);

  // Live: abonare MEREU activă (enabled=true), ca hub-ul să fie conectat și handler-ul atașat
  // înainte de start(). Reacționează doar prin refs — cât timp așteptăm (`waitingRef`) și doar
  // pentru comanda curentă — ca să nu depindă de un flag de state aplicat la randarea următoare.
  useLiveEvent<OrderStatusChangedPayload>(
    ORDERS_HUB,
    "OrderStatusChanged",
    (payload) => {
      if (!waitingRef.current || payload?.orderId !== orderIdRef.current) return;
      const outcome = outcomeForStatus(payload.status);
      if (outcome) settle(outcome);
    },
    true,
  );

  const start = useCallback(
    (orderId: string): Promise<AwaitOutcome> => {
      orderIdRef.current = orderId;
      settledRef.current = false;
      waitingRef.current = true;
      return new Promise<AwaitOutcome>((resolve) => {
        resolveRef.current = resolve;
        // Rezerva: interogarea periodică. Dacă live-ul a rezolvat deja, pollOutcome se oprește
        // la primul `isCancelled()` (settledRef) și rezultatul lui e ignorat de `settle`.
        void pollOutcome(orderId, () => settledRef.current || !mounted.current).then((outcome) =>
          settle(outcome),
        );
      });
    },
    [settle],
  );

  return { start, cancel };
}
