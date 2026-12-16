import { LogIn } from "lucide-react";
import { useTranslation } from "react-i18next";
import { Navigate, useSearchParams } from "react-router-dom";
import { useAuth } from "../../auth/AuthProvider";
import { ROLE_HOME } from "../../auth/keycloak";
import { AuthUnavailable } from "../../components/Guards";
import { Loading, Notice } from "../../components/States";

/** Acceptă doar căi interne („/admin/stoc"), ca un link extern să nu poată redirecționa în afara aplicației. */
function safeReturn(value: string | null): string | null {
  return value && value.startsWith("/") && !value.startsWith("//") ? value : null;
}

/**
 * Prima pagină: intrare în cont sau cont nou de student. Formularele sunt pe serverul Keycloak
 * (parola nu trece prin aplicația noastră); aici doar alegi ce vrei să faci.
 */
export function Welcome() {
  const { t } = useTranslation();
  const { status, user, login, register } = useAuth();
  const [params] = useSearchParams();
  const returnTo = safeReturn(params.get("inapoi"));
  const expired = params.get("motiv") === "expirat";

  if (status === "loading") return <Loading label={t("guards.checkingSession")} />;
  if (status === "unavailable") return <AuthUnavailable />;
  if (status === "authenticated" && user) {
    return <Navigate to={returnTo ?? (user.role ? ROLE_HOME[user.role] : "/fara-rol")} replace />;
  }

  return (
    <section className="welcome">
      <div className="welcome__text">
        <p className="brand brand--large">
          {t("nav.brand")} <span className="brand__sub">{t("nav.brandSub")}</span>
        </p>
        <h1 className="h1">{t("welcome.heading")}</h1>
        <p className="lead">{t("welcome.lead")}</p>
      </div>

      <div className="welcome__card panel">
        {(expired || status === "expired") && <Notice tone="error">{t("welcome.sessionExpired")}</Notice>}
        <button type="button" className="btn btn--primary btn--block" onClick={() => login(returnTo ?? "/intra")}>
          <LogIn size={18} aria-hidden="true" />
          {t("welcome.login")}
        </button>
        <p className="welcome__alt">
          {t("welcome.noAccountQuestion")}{" "}
          <button type="button" className="link" onClick={() => register("/intra")}>
            {t("welcome.createStudentAccount")}
          </button>
        </p>
        <p className="hint">{t("welcome.accountsHint")}</p>

        {import.meta.env.DEV && (
          <details className="dev-accounts">
            <summary>{t("welcome.testAccountsTitle")}</summary>
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">{t("welcome.tableRole")}</th>
                  <th scope="col">{t("welcome.tableUser")}</th>
                  <th scope="col">{t("welcome.tablePassword")}</th>
                </tr>
              </thead>
              <tbody>
                <tr>
                  <td>{t("role.student")}</td>
                  <td>student1</td>
                  <td>student1</td>
                </tr>
                <tr>
                  <td>{t("role.kitchen")}</td>
                  <td>kitchen1</td>
                  <td>kitchen1</td>
                </tr>
                <tr>
                  <td>{t("role.admin")}</td>
                  <td>admin1</td>
                  <td>admin123</td>
                </tr>
              </tbody>
            </table>
          </details>
        )}
      </div>
    </section>
  );
}

/** Cont fără niciun rol cunoscut (ex. creat manual în Keycloak fără rol). */
export function NoRole() {
  const { t } = useTranslation();
  const { logout } = useAuth();
  return (
    <section className="narrow center-page">
      <h1 className="h1">{t("welcome.noRoleTitle")}</h1>
      <p className="lead">{t("welcome.noRoleLead")}</p>
      <p>
        <button type="button" className="btn btn--secondary" onClick={logout}>
          {t("welcome.logout")}
        </button>
      </p>
    </section>
  );
}
