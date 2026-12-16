// Detectează confirmarea unei comenzi aflate în plată, combinând DOUĂ semnale:
//  (1) live: mesajul SignalR „OrderStatusChanged" de pe /hubs/orders — reacționează instant la
//      confirmarea venită prin webhook (fără să aștepte următoarea interogare);
//  (2) interogare periodică (pollUntilPlaced) ca rezervă, când evenimentul nu ajunge (ex. RabbitMQ oprit).
//
// Primul semnal care ajunge câștigă; al doilea devine no-op (flag `settled`), deci nu se navighează
// de două ori. Totul se oprește curat la demontare (mounted ref + dezabonarea din useLiveEvent).
import { useCallback, useEffect, useRef, useState } from "react";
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
const POLL_TIMEOUT_MS = 30_000;

/** Rezultatul așteptării: a ajuns Placed, a fost anulată, sau a expirat fără confirmare. */
export type AwaitOutcome = "placed" | "cancelled" | "timeout";

/** Interoghează comanda până devine Placed/Cancelled sau până la timeout. */
async function pollOutcome(orderId: string, isCancelled: () => boolean): Promise<AwaitOutcome> {
  const deadline = Date.now() + POLL_TIMEOUT_MS;
  while (Date.now() < deadline && !isCancelled()) {
    try {
      const order = await api.student.order(orderId);
      if (order.status === OrderStatus.Placed) return "placed";
      if (order.status === OrderStatus.Cancelled) return "cancelled";
    } catch {
      // O eroare punctuală de rețea nu oprește interogarea; reîncercăm până la timeout.
    }
    await new Promise((resolve) => setTimeout(resolve, POLL_INTERVAL_MS));
  }
  return "timeout";
}

/**
 * Întoarce `start(orderId)`: pornește așteptarea confirmării (live + polling) și rezolvă O SINGURĂ
 * dată, cu primul semnal care sosește. Dezabonarea live e gestionată de useLiveEvent; `active`
 * controlează dacă handler-ul live reacționează (doar cât timp așteptăm confirmarea).
 */
export function useAwaitOrderPlaced() {
  const [active, setActive] = useState(false);
  const orderIdRef = useRef<string | null>(null);
  const settledRef = useRef(false);
  const resolveRef = useRef<((o: AwaitOutcome) => void) | null>(null);
  const mounted = useRef(true);

  useEffect(
    () => () => {
      mounted.current = false;
    },
    [],
  );

  // Rezolvă o singură dată: primul semnal câștigă, restul sunt no-op.
  const settle = useCallback((outcome: AwaitOutcome) => {
    if (settledRef.current) return;
    settledRef.current = true;
    setActive(false);
    const resolve = resolveRef.current;
    resolveRef.current = null;
    resolve?.(outcome);
  }, []);

  // Live: reacționează instant când serverul anunță statusul ACESTEI comenzi.
  useLiveEvent<OrderStatusChangedPayload>(
    ORDERS_HUB,
    "OrderStatusChanged",
    (payload) => {
      if (!active || payload?.orderId !== orderIdRef.current) return;
      if (payload.status === OrderStatus.Placed) settle("placed");
      else if (payload.status === OrderStatus.Cancelled) settle("cancelled");
    },
    active,
  );

  const start = useCallback(
    (orderId: string): Promise<AwaitOutcome> => {
      orderIdRef.current = orderId;
      settledRef.current = false;
      setActive(true);
      return new Promise<AwaitOutcome>((resolve) => {
        resolveRef.current = resolve;
        // Rezerva: interogarea periodică. Dacă live-ul a rezolvat deja, pollOutcome se oprește
        // la primul `isCancelled()` (settledRef) și rezultatul lui e ignorat de `settle`.
        void pollOutcome(orderId, () => settledRef.current || !mounted.current).then((outcome) => {
          if (outcome !== "timeout") settle(outcome);
          else settle("timeout");
        });
      });
    },
    [settle],
  );

  return { start };
}
