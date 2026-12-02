import type { ReactNode } from "react";
import { errorMessage, type ErrorContext } from "../api/errors";

export function Loading({ label = "Se încarcă…" }: { label?: string }) {
  return (
    <div className="state" role="status" aria-live="polite">
      <span className="spinner" aria-hidden="true" />
      {label}
    </div>
  );
}

export function Empty({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="state state--empty">
      <p className="state__title">{title}</p>
      {children && <div className="state__body">{children}</div>}
    </div>
  );
}

export function ErrorState({
  error,
  context,
  onRetry,
}: {
  error: unknown;
  context?: ErrorContext;
  onRetry?: () => void;
}) {
  return (
    <div className="state state--error" role="alert">
      <p className="state__title">{errorMessage(error, context)}</p>
      {onRetry && (
        <button type="button" className="btn btn--secondary" onClick={onRetry}>
          Încearcă din nou
        </button>
      )}
    </div>
  );
}

/** Mesaj scurt în pagină după o acțiune (succes, avertisment sau eroare). */
export function Notice({
  tone,
  children,
  onClose,
}: {
  tone: "success" | "warning" | "error";
  children: ReactNode;
  onClose?: () => void;
}) {
  return (
    <div className={`notice notice--${tone}`} role={tone === "error" ? "alert" : "status"}>
      <span className="notice__mark" aria-hidden="true">
        {tone === "success" ? "✓" : "!"}
      </span>
      <span className="notice__text">{children}</span>
      {onClose && (
        <button type="button" className="link notice__close" onClick={onClose}>
          Închide
        </button>
      )}
    </div>
  );
}

/** Schelet de listă: arată forma conținutului cât se încarcă, fără spinner pe tot ecranul. */
export function ListSkeleton({ rows = 3, label = "Se încarcă…" }: { rows?: number; label?: string }) {
  return (
    <div className="list-skeleton" role="status" aria-live="polite">
      {Array.from({ length: rows }, (_, i) => (
        <span key={i} className="skeleton skeleton--row" />
      ))}
      <span className="visually-hidden">{label}</span>
    </div>
  );
}
