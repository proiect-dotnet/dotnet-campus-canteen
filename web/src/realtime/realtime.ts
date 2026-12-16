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

// SignalR connects DIRECTLY to the backend, not through the Vite dev proxy whose WebSocket
// upgrade for /hubs is unreliable ("stopped during negotiation"). In dev this is the .NET
// origin (http://localhost:5119); the backend allows this origin via CORS. In production the
// app and API share an origin, so leave VITE_HUB_BASE empty and the relative /hubs path is used.
const HUB_BASE = import.meta.env.VITE_HUB_BASE ?? "";
const hubUrl = (path: string) => (HUB_BASE ? `${HUB_BASE}${path}` : path);

export type LiveStatus = "connecting" | "connected" | "reconnecting" | "offline";

const MAX_DELAY_MS = 30_000;
const STOP_GRACE_MS = 150;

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
  private stopTimer: number | undefined;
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

  /** Pornește conexiunea la primul utilizator și o oprește după ultimul (cu o mică fereastră de grație). */
  acquire(): () => void {
    window.clearTimeout(this.stopTimer);
    this.stopTimer = undefined;
    this.users += 1;
    if (this.users === 1 && this.stopped) this.start();
    return () => {
      this.users = Math.max(0, this.users - 1);
      if (this.users === 0) {
        window.clearTimeout(this.stopTimer);
        // Brief grace period keeps the connection alive across React StrictMode double-mounts
        // and immediate route transitions between pages sharing the same hub, avoiding aborted negotiations.
        this.stopTimer = window.setTimeout(() => {
          this.stopTimer = undefined;
          if (this.users === 0) void this.stop();
        }, STOP_GRACE_MS);
      }
    };
  }

  async stop(): Promise<void> {
    this.stopped = true;
    window.clearTimeout(this.stopTimer);
    this.stopTimer = undefined;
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
        .withUrl(hubUrl(this.path), { accessTokenFactory: async () => (await accessToken()) ?? "" })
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

/**
 * Kill-switch pentru SignalR. Când hub-urile nu se pot conecta (ex. upgrade-ul WebSocket prin
 * proxy-ul de dezvoltare eșuează), clientul reîncearcă agresiv și poate satura pool-ul de
 * conexiuni HTTP/1.1 al proxy-ului, blocând request-urile normale (ex. polling-ul plății).
 * Setează VITE_DISABLE_REALTIME=true ca să dezactivezi complet live-ul; aplicația cade pe
 * reîmprospătarea periodică (useAsync / useLiveRefresh) și pe polling, care acoperă UX-ul.
 */
const REALTIME_DISABLED = import.meta.env.VITE_DISABLE_REALTIME === "true";

/** Ține conexiunea deschisă cât timp componenta e afișată și întoarce starea ei. */
export function useLiveStatus(path: string, enabled = true): LiveStatus {
  const effectiveEnabled = enabled && !REALTIME_DISABLED;
  const c = channel(path);
  useEffect(() => (effectiveEnabled ? c.acquire() : undefined), [c, effectiveEnabled]);
  return useSyncExternalStore(c.subscribeStatus, c.getStatus);
}

/** Primește mesajele `method` de pe hub (cel mai nou handler, fără reabonări la fiecare randare). */
export function useLiveEvent<T>(path: string, method: string, handler: (payload: T) => void, enabled = true): LiveStatus {
  const effectiveEnabled = enabled && !REALTIME_DISABLED;
  const status = useLiveStatus(path, effectiveEnabled);
  const ref = useRef(handler);
  ref.current = handler;
  useEffect(() => {
    if (!effectiveEnabled) return;
    return channel(path).on(method, (p) => ref.current(p as T));
  }, [path, method, effectiveEnabled]);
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
