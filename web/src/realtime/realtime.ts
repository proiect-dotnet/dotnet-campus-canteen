// Singurul modul care deschide conexiuni SignalR. O conexiune per hub, partajată de toate paginile.
//  - autentificare cu token-ul Keycloak (în query string, singura variantă pentru WebSocket);
//  - reconectare automată cu pauză crescătoare (1 s, 2 s, 4 s … maximum 30 s), fără să renunțe;
//  - handler-ele se înregistrează o singură dată pe conexiune, deci nu apar dubluri după reconectare;
//  - când conexiunea cade, paginile trec pe interogare periodică (vezi useLiveRefresh);
//  - la delogare, stopAllRealtime() închide totul curat.
import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from "@microsoft/signalr";
import { useEffect, useRef, useSyncExternalStore } from "react";
import { accessToken } from "../api/client";

export const STOCK_HUB = "/hubs/stock";
export const ORDERS_HUB = "/hubs/orders";

export type LiveStatus = "connecting" | "connected" | "reconnecting" | "offline";

const MAX_DELAY_MS = 30_000;

/** Pauza înainte de încercarea `attempt` (0, 1, 2 …): 1 s, 2 s, 4 s … până la 30 s. */
export function backoffDelay(attempt: number): number {
  return Math.min(MAX_DELAY_MS, 1000 * 2 ** Math.max(0, attempt));
}

type Handler = (payload: unknown) => void;

class LiveChannel {
  private connection: HubConnection | null = null;
  private status: LiveStatus = "offline";
  private readonly statusListeners = new Set<() => void>();
  private readonly handlers = new Map<string, Set<Handler>>();
  private readonly registered = new Set<string>();
  private users = 0;
  private attempt = 0;
  private retryTimer: number | undefined;
  private stopped = true;

  constructor(private readonly path: string) {}

  getStatus = () => this.status;

  subscribeStatus = (listener: () => void) => {
    this.statusListeners.add(listener);
    return () => {
      this.statusListeners.delete(listener);
    };
  };

  /** Ascultă un mesaj de pe hub. Întoarce funcția de dezabonare. */
  on(method: string, handler: Handler): () => void {
    let set = this.handlers.get(method);
    if (!set) {
      set = new Set();
      this.handlers.set(method, set);
    }
    set.add(handler);
    this.register(method);
    return () => {
      set.delete(handler);
    };
  }

  /** Pornește conexiunea la primul utilizator și o oprește după ultimul. */
  acquire(): () => void {
    this.users += 1;
    if (this.users === 1) this.start();
    return () => {
      this.users -= 1;
      if (this.users === 0) void this.stop();
    };
  }

  async stop(): Promise<void> {
    this.stopped = true;
    window.clearTimeout(this.retryTimer);
    const connection = this.connection;
    this.connection = null;
    this.registered.clear();
    this.setStatus("offline");
    if (connection) await connection.stop().catch(() => undefined);
  }

  private setStatus(next: LiveStatus) {
    if (this.status === next) return;
    this.status = next;
    this.statusListeners.forEach((l) => l());
  }

  private register(method: string) {
    if (!this.connection || this.registered.has(method)) return;
    this.registered.add(method);
    this.connection.on(method, (payload: unknown) => this.handlers.get(method)?.forEach((h) => h(payload)));
  }

  private start() {
    this.stopped = false;
    if (!this.connection) {
      this.connection = new HubConnectionBuilder()
        .withUrl(this.path, { accessTokenFactory: async () => (await accessToken()) ?? "" })
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (ctx) => backoffDelay(ctx.previousRetryCount) })
        .configureLogging(LogLevel.Warning)
        .build();
      this.connection.onreconnecting(() => this.setStatus("reconnecting"));
      this.connection.onreconnected(() => {
        this.attempt = 0;
        this.setStatus("connected");
      });
      this.connection.onclose(() => {
        if (this.stopped) return;
        this.setStatus("offline");
        this.scheduleRetry();
      });
      this.handlers.forEach((_, method) => this.register(method));
    }
    void this.connect();
  }

  private async connect() {
    const connection = this.connection;
    if (this.stopped || !connection || connection.state !== HubConnectionState.Disconnected) return;
    this.setStatus(this.attempt === 0 ? "connecting" : "reconnecting");
    try {
      await connection.start();
      this.attempt = 0;
      this.setStatus("connected");
    } catch {
      if (this.stopped) return;
      this.setStatus("offline");
      this.scheduleRetry();
    }
  }

  private scheduleRetry() {
    window.clearTimeout(this.retryTimer);
    const delay = backoffDelay(this.attempt);
    this.attempt += 1;
    this.retryTimer = window.setTimeout(() => void this.connect(), delay);
  }
}

const channels = new Map<string, LiveChannel>();

function channel(path: string): LiveChannel {
  let c = channels.get(path);
  if (!c) {
    c = new LiveChannel(path);
    channels.set(path, c);
  }
  return c;
}

/** Închide toate conexiunile (la delogare). */
export async function stopAllRealtime(): Promise<void> {
  await Promise.all([...channels.values()].map((c) => c.stop()));
}

/** Ține conexiunea deschisă cât timp componenta e afișată și întoarce starea ei. */
export function useLiveStatus(path: string, enabled = true): LiveStatus {
  const c = channel(path);
  useEffect(() => (enabled ? c.acquire() : undefined), [c, enabled]);
  return useSyncExternalStore(c.subscribeStatus, c.getStatus);
}

/** Primește mesajele `method` de pe hub (cel mai nou handler, fără reabonări la fiecare randare). */
export function useLiveEvent<T>(path: string, method: string, handler: (payload: T) => void, enabled = true): LiveStatus {
  const status = useLiveStatus(path, enabled);
  const ref = useRef(handler);
  ref.current = handler;
  useEffect(() => {
    if (!enabled) return;
    return channel(path).on(method, (p) => ref.current(p as T));
  }, [path, method, enabled]);
  return status;
}

/**
 * Reîmprospătează datele unei pagini:
 *  - imediat când sosește un mesaj `method`;
 *  - imediat după (re)conectare, ca să prindă ce s-a pierdut cât a fost căzută;
 *  - la fiecare `fallbackMs` cât timp NU există conexiune live (interogare periodică).
 */
export function useLiveRefresh(path: string, method: string, refresh: () => void, fallbackMs = 15_000, enabled = true): LiveStatus {
  const ref = useRef(refresh);
  ref.current = refresh;
  const status = useLiveEvent(path, method, () => ref.current(), enabled);

  const previous = useRef(status);
  useEffect(() => {
    if (status === "connected" && previous.current !== "connected") ref.current();
    previous.current = status;
  }, [status]);

  useEffect(() => {
    if (!enabled || status === "connected") return;
    const timer = window.setInterval(() => {
      if (document.visibilityState === "visible") ref.current();
    }, fallbackMs);
    return () => window.clearInterval(timer);
  }, [status, fallbackMs, enabled]);

  return status;
}
