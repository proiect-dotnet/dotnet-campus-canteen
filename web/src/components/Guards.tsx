import { Lock } from "lucide-react";
import type { ReactNode } from "react";
import { Link, Navigate, useLocation } from "react-router-dom";
import { useAuth } from "../auth/AuthProvider";
import { ROLE_HOME, ROLE_LABEL, type Role } from "../auth/keycloak";
import { Loading } from "./States";

/** Unde se întoarce utilizatorul după login: pagina pe care o ceruse. */
export function loginPath(pathname: string, expired = false): string {
  const params = new URLSearchParams({ inapoi: pathname });
  if (expired) params.set("motiv", "expirat");
  return `/intra?${params}`;
}

/**
 * Rută protejată: fără sesiune → pagina de intrare (cu pagina dorită reținută);
 * sesiune expirată → la fel, cu mesaj; rol greșit → „Nu ai acces aici", nu o pagină goală.
 * Protecția reală e în API (401/403); garda doar alege ce ecran să arate.
 */
export function RequireRole({ roles, children }: { roles: Role[]; children: ReactNode }) {
  const { status, user } = useAuth();
  const location = useLocation();

  if (status === "loading") return <Loading label="Se verifică sesiunea…" />;
  if (status === "unavailable") return <AuthUnavailable />;
  if (status === "anonymous" || status === "expired" || !user) {
    return <Navigate to={loginPath(location.pathname + location.search, status === "expired")} replace />;
  }
  if (!user.roles.some((r) => roles.includes(r as Role))) return <NoAccess />;
  return <>{children}</>;
}

export function NoAccess() {
  const { user } = useAuth();
  const home = user?.role ? ROLE_HOME[user.role] : "/intra";
  return (
    <section className="narrow center-page">
      <Lock size={28} aria-hidden="true" className="center-page__icon" />
      <h1 className="h1">Nu ai acces aici</h1>
      <p className="lead">
        Pagina aceasta e pentru alt rol.
        {user?.role && (
          <>
            {" "}
            Contul tău este de <strong>{ROLE_LABEL[user.role].toLowerCase()}</strong>.
          </>
        )}
      </p>
      <p>
        <Link to={home} className="btn btn--primary">
          Mergi la zona ta
        </Link>
      </p>
    </section>
  );
}

export function AuthUnavailable() {
  return (
    <section className="narrow center-page" role="alert">
      <h1 className="h1">Nu putem verifica autentificarea</h1>
      <p className="lead">Serverul de autentificare (Keycloak) nu răspunde. Verifică dacă rulează și încearcă din nou.</p>
      <p>
        <button type="button" className="btn btn--primary" onClick={() => window.location.reload()}>
          Încearcă din nou
        </button>
      </p>
    </section>
  );
}
