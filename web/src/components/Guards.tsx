import { Lock } from "lucide-react";
import type { ReactNode } from "react";
import { Trans, useTranslation } from "react-i18next";
import { Link, Navigate, useLocation } from "react-router-dom";
import { useAuth } from "../auth/AuthProvider";
import { ROLE_HOME, ROLE_LABEL_KEY, type Role } from "../auth/keycloak";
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
  const { t } = useTranslation();
  const { status, user } = useAuth();
  const location = useLocation();

  if (status === "loading") return <Loading label={t("guards.checkingSession")} />;
  if (status === "unavailable") return <AuthUnavailable />;
  if (status === "anonymous" || status === "expired" || !user) {
    return <Navigate to={loginPath(location.pathname + location.search, status === "expired")} replace />;
  }
  if (!user.roles.some((r) => roles.includes(r as Role))) return <NoAccess />;
  return <>{children}</>;
}

export function NoAccess() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const home = user?.role ? ROLE_HOME[user.role] : "/intra";
  return (
    <section className="narrow center-page">
      <Lock size={28} aria-hidden="true" className="center-page__icon" />
      <h1 className="h1">{t("guards.noAccessTitle")}</h1>
      <p className="lead">
        {t("guards.noAccessLead")}
        {user?.role && (
          <>
            {" "}
            <Trans
              i18nKey="guards.noAccessRole"
              values={{ role: t(ROLE_LABEL_KEY[user.role]).toLowerCase() }}
              components={[<strong />]}
            />
          </>
        )}
      </p>
      <p>
        <Link to={home} className="btn btn--primary">
          {t("guards.goToYourArea")}
        </Link>
      </p>
    </section>
  );
}

export function AuthUnavailable() {
  const { t } = useTranslation();
  return (
    <section className="narrow center-page" role="alert">
      <h1 className="h1">{t("guards.authUnavailableTitle")}</h1>
      <p className="lead">{t("guards.authUnavailableLead")}</p>
      <p>
        <button type="button" className="btn btn--primary" onClick={() => window.location.reload()}>
          {t("states.retry")}
        </button>
      </p>
    </section>
  );
}
