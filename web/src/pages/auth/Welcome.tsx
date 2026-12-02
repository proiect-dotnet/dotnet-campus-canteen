import { LogIn } from "lucide-react";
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
  const { status, user, login, register } = useAuth();
  const [params] = useSearchParams();
  const returnTo = safeReturn(params.get("inapoi"));
  const expired = params.get("motiv") === "expirat";

  if (status === "loading") return <Loading label="Se verifică sesiunea…" />;
  if (status === "unavailable") return <AuthUnavailable />;
  if (status === "authenticated" && user) {
    return <Navigate to={returnTo ?? (user.role ? ROLE_HOME[user.role] : "/fara-rol")} replace />;
  }

  return (
    <section className="welcome">
      <div className="welcome__text">
        <p className="brand brand--large">
          Cantina <span className="brand__sub">din campus</span>
        </p>
        <h1 className="h1">Comanzi dimineața, ridici la ora ta.</h1>
        <p className="lead">Studenții comandă din meniul zilei, bucătăria pregătește comenzile, administrația urmărește stocul și cererea.</p>
      </div>

      <div className="welcome__card panel">
        {(expired || status === "expired") && (
          <Notice tone="error">Sesiunea a expirat. Intră din nou în cont; te întorci la pagina la care erai.</Notice>
        )}
        <button type="button" className="btn btn--primary btn--block" onClick={() => login(returnTo ?? "/intra")}>
          <LogIn size={18} aria-hidden="true" />
          Intră în cont
        </button>
        <p className="welcome__alt">
          Ești student și nu ai cont?{" "}
          <button type="button" className="link" onClick={() => register("/intra")}>
            Creează cont de student
          </button>
        </p>
        <p className="hint">
          Conturile de bucătar și de administrator le creează administratorul. Login-ul și înregistrarea se fac pe serverul
          de autentificare al cantinei (Keycloak).
        </p>

        {import.meta.env.DEV && (
          <details className="dev-accounts">
            <summary>Conturi de test (doar pentru dezvoltare)</summary>
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">Rol</th>
                  <th scope="col">Utilizator</th>
                  <th scope="col">Parolă</th>
                </tr>
              </thead>
              <tbody>
                <tr>
                  <td>Student</td>
                  <td>student1</td>
                  <td>student1</td>
                </tr>
                <tr>
                  <td>Bucătar</td>
                  <td>kitchen1</td>
                  <td>kitchen1</td>
                </tr>
                <tr>
                  <td>Administrator</td>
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
  const { logout } = useAuth();
  return (
    <section className="narrow center-page">
      <h1 className="h1">Contul nu are încă un rol</h1>
      <p className="lead">Cere administratorului să-ți atribuie rolul de student sau de bucătar.</p>
      <p>
        <button type="button" className="btn btn--secondary" onClick={logout}>
          Ieși din cont
        </button>
      </p>
    </section>
  );
}
