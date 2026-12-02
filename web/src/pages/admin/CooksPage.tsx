import { Eye, EyeOff } from "lucide-react";
import { useState, type FormEvent } from "react";
import { cooksApi, cookErrorMessage } from "../../api/keycloakAdmin";
import { Empty, ListSkeleton, Notice } from "../../components/States";
import { useAsync } from "../../lib/useAsync";

const USERNAME = /^[a-z0-9._-]{3,30}$/;
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/** Conturile de bucătar: listă + creare. Înregistrarea publică nu poate crea bucătari. */
export function CooksPage() {
  const cooks = useAsync(() => cooksApi.list(), []);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  const list = cooks.state.kind === "ready" ? [...cooks.state.data].sort((a, b) => a.username.localeCompare(b.username, "ro")) : [];

  return (
    <section>
      <div className="toolbar">
        <div>
          <h1 className="h1">Bucătari</h1>
          <p className="refresh-note">Conturile cu rolul de bucătar. Studenții își fac singuri cont; bucătarii îi adaugi tu.</p>
        </div>
      </div>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      <div className="split split--wide-left">
        <div>
          {cooks.state.kind === "loading" && <ListSkeleton rows={3} label="Se încarcă bucătarii…" />}
          {cooks.state.kind === "error" && (
            <div className="state state--error" role="alert">
              <p className="state__title">{cookErrorMessage(cooks.state.error)}</p>
              <button type="button" className="btn btn--secondary" onClick={cooks.reload}>
                Încearcă din nou
              </button>
            </div>
          )}
          {cooks.state.kind === "ready" && list.length === 0 && <Empty title="Niciun bucătar încă. Adaugă primul din formular." />}
          {list.length > 0 && (
            <ul className="rows rows--bordered">
              {list.map((c) => (
                <li key={c.id} className="row">
                  <div className="row__main">
                    <span className="row__title">{[c.firstName, c.lastName].filter(Boolean).join(" ") || c.username}</span>
                    <span className="row__sub">
                      {c.username}
                      {c.email && <> · {c.email}</>}
                    </span>
                  </div>
                  <div className="row__side">{!c.enabled && <span className="tag">Dezactivat</span>}</div>
                </li>
              ))}
            </ul>
          )}
        </div>

        <NewCookForm
          onCreated={async (username) => {
            setNotice({
              tone: "success",
              text: `Contul „${username}" a fost creat. Bucătarul intră cu parola temporară și o schimbă la primul login.`,
            });
            await cooks.refresh();
          }}
          onError={(text) => setNotice({ tone: "error", text })}
        />
      </div>
    </section>
  );
}

function NewCookForm({ onCreated, onError }: { onCreated: (username: string) => Promise<void>; onError: (text: string) => void }) {
  const [form, setForm] = useState({ username: "", firstName: "", lastName: "", email: "", temporaryPassword: "" });
  const [touched, setTouched] = useState<Record<string, boolean>>({});
  const [showPassword, setShowPassword] = useState(false);
  const [busy, setBusy] = useState(false);

  const errors: Record<keyof typeof form, string | null> = {
    username: USERNAME.test(form.username) ? null : "3–30 caractere: litere mici, cifre, punct, cratimă sau _.",
    firstName: form.firstName.trim() ? null : "Scrie prenumele.",
    lastName: form.lastName.trim() ? null : "Scrie numele.",
    email: EMAIL.test(form.email.trim()) ? null : "Scrie un email valid.",
    temporaryPassword:
      form.temporaryPassword.length >= 8 && /\d/.test(form.temporaryPassword) ? null : "Minimum 8 caractere, dintre care cel puțin o cifră.",
  };
  const show = (k: keyof typeof form) => (touched[k] ? errors[k] : null);
  const set = (k: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [k]: value }));

  async function submit(e: FormEvent) {
    e.preventDefault();
    setTouched({ username: true, firstName: true, lastName: true, email: true, temporaryPassword: true });
    if (Object.values(errors).some(Boolean)) return;
    setBusy(true);
    try {
      await cooksApi.create({ ...form, email: form.email.trim(), firstName: form.firstName.trim(), lastName: form.lastName.trim() });
      await onCreated(form.username);
      setForm({ username: "", firstName: "", lastName: "", email: "", temporaryPassword: "" });
      setTouched({});
    } catch (err) {
      onError(cookErrorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  const field = (k: keyof typeof form, label: string, props: Record<string, string> = {}) => (
    <div className="field">
      <label htmlFor={`cook-${k}`}>{label}</label>
      <input
        id={`cook-${k}`}
        value={form[k]}
        onChange={(e) => set(k)(e.target.value)}
        onBlur={() => setTouched((t) => ({ ...t, [k]: true }))}
        aria-invalid={!!show(k)}
        aria-describedby={show(k) ? `cook-${k}-msg` : undefined}
        {...props}
      />
      {show(k) && (
        <p id={`cook-${k}-msg`} className="field__error">
          {show(k)}
        </p>
      )}
    </div>
  );

  return (
    <form className="panel form" onSubmit={submit} noValidate aria-labelledby="new-cook">
      <h2 id="new-cook" className="h2">
        Bucătar nou
      </h2>
      <div className="field-row">
        {field("firstName", "Prenume", { autoComplete: "off" })}
        {field("lastName", "Nume", { autoComplete: "off" })}
      </div>
      {field("username", "Nume de utilizator", { autoComplete: "off", autoCapitalize: "none", spellCheck: "false" })}
      {field("email", "Email", { type: "email", autoComplete: "off" })}

      <div className="field">
        <label htmlFor="cook-temporaryPassword">Parolă temporară</label>
        <div className="password">
          <input
            id="cook-temporaryPassword"
            type={showPassword ? "text" : "password"}
            autoComplete="new-password"
            value={form.temporaryPassword}
            onChange={(e) => set("temporaryPassword")(e.target.value)}
            onBlur={() => setTouched((t) => ({ ...t, temporaryPassword: true }))}
            aria-invalid={!!show("temporaryPassword")}
            aria-describedby="cook-password-msg"
          />
          <button
            type="button"
            className="password__toggle"
            onClick={() => setShowPassword((v) => !v)}
            aria-pressed={showPassword}
            aria-label={showPassword ? "Ascunde parola" : "Arată parola"}
          >
            {showPassword ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
          </button>
        </div>
        <p id="cook-password-msg" className={show("temporaryPassword") ? "field__error" : "hint"}>
          {show("temporaryPassword") ?? "Minimum 8 caractere, cel puțin o cifră. Bucătarul o schimbă la primul login."}
        </p>
      </div>

      <button className="btn btn--primary btn--block" disabled={busy}>
        {busy ? "Se creează…" : "Creează contul"}
      </button>
    </form>
  );
}
