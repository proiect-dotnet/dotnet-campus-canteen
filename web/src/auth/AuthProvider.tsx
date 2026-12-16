import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { connectAuth } from "../api/client";
import { stopAllRealtime } from "../realtime/realtime";
import { initKeycloak, keycloak, primaryRole, type Role } from "./keycloak";

export interface CurrentUser {
  id: string;
  username: string;
  firstName: string;
  lastName: string;
  roles: string[];
  role: Role | null;
}

type Status = "loading" | "anonymous" | "authenticated" | "expired" | "unavailable";

interface AuthContextValue {
  status: Status;
  user: CurrentUser | null;
  /** Trimite la pagina Keycloak de login; după login se întoarce la `returnTo`. */
  login: (returnTo?: string) => void;
  /** Pagina Keycloak de înregistrare: conturile noi primesc automat doar rolul de student. */
  register: (returnTo?: string) => void;
  logout: () => void;
  /** Token valid cel puțin 30 de secunde; dacă nu se mai poate reînnoi, sesiunea e marcată expirată. */
  getToken: () => Promise<string | null>;
  markExpired: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

function readUser(): CurrentUser | null {
  const t = keycloak.tokenParsed as
    | { sub?: string; preferred_username?: string; given_name?: string; family_name?: string; realm_access?: { roles?: string[] } }
    | undefined;
  if (!t?.sub) return null;
  const roles = t.realm_access?.roles ?? [];
  return {
    id: t.sub,
    username: t.preferred_username ?? "",
    firstName: t.given_name ?? "",
    lastName: t.family_name ?? "",
    roles,
    role: primaryRole(roles),
  };
}

const absolute = (path: string) => `${window.location.origin}${path.startsWith("/") ? path : `/${path}`}`;

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<Status>("loading");
  const [user, setUser] = useState<CurrentUser | null>(null);

  useEffect(() => {
    let cancelled = false;
    initKeycloak()
      .then((authenticated) => {
        if (cancelled) return;
        setUser(authenticated ? readUser() : null);
        setStatus(authenticated ? "authenticated" : "anonymous");
      })
      .catch(() => {
        if (!cancelled) setStatus("unavailable");
      });

    keycloak.onAuthRefreshSuccess = () => setUser(readUser());
    keycloak.onAuthRefreshError = () => setStatus("expired");
    keycloak.onAuthLogout = () => setStatus("expired");
    return () => {
      cancelled = true;
    };
  }, []);

  const markExpired = useCallback(() => setStatus("expired"), []);

  const getToken = useCallback(async () => {
    if (!keycloak.authenticated) return null;
    try {
      await keycloak.updateToken(30);
      return keycloak.token ?? null;
    } catch {
      setStatus("expired");
      return null;
    }
  }, []);

  useEffect(() => connectAuth({ getToken, onUnauthorized: markExpired }), [getToken, markExpired]);

  const value = useMemo<AuthContextValue>(
    () => ({
      status,
      user,
      login: (returnTo = "/") => void keycloak.login({ redirectUri: absolute(returnTo), locale: "ro" }),
      register: (returnTo = "/") => void keycloak.register({ redirectUri: absolute(returnTo), locale: "ro" }),
      // Închide întâi conexiunile SignalR, apoi iese din Keycloak.
      logout: () => void stopAllRealtime().finally(() => keycloak.logout({ redirectUri: absolute("/intra") })),
      getToken,
      markExpired,
    }),
    [status, user, getToken, markExpired],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth trebuie folosit în interiorul AuthProvider");
  return ctx;
}
