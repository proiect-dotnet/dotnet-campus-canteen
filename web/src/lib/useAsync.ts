import { useCallback, useEffect, useRef, useState } from "react";

export type AsyncState<T> =
  | { kind: "loading" }
  | { kind: "error"; error: unknown }
  | { kind: "ready"; data: T };

/**
 * Încarcă date și ține minte starea (încărcare / eroare / gata).
 * `pollMs` reîmprospătează în fundal fără să mai arate „Se încarcă".
 */
export function useAsync<T>(load: () => Promise<T>, deps: unknown[], pollMs?: number) {
  const [state, setState] = useState<AsyncState<T>>({ kind: "loading" });
  const loadRef = useRef(load);
  loadRef.current = load;
  const generation = useRef(0);

  const run = useCallback(async (background: boolean) => {
    const gen = ++generation.current;
    if (!background) setState({ kind: "loading" });
    try {
      const data = await loadRef.current();
      if (gen === generation.current) setState({ kind: "ready", data });
    } catch (error) {
      // O eroare la reîmprospătarea din fundal nu ascunde datele deja afișate.
      if (gen === generation.current && !background) setState({ kind: "error", error });
    }
  }, []);

  useEffect(() => {
    void run(false);
    if (!pollMs) return;
    const timer = window.setInterval(() => {
      if (document.visibilityState === "visible") void run(true);
    }, pollMs);
    return () => window.clearInterval(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, deps);

  return {
    state,
    reload: () => run(false),
    refresh: () => run(true),
    setData: (data: T) => setState({ kind: "ready", data }),
  };
}
