import { createContext, useContext, type ReactNode } from "react";
import { api } from "../../api/client";
import type { Me } from "../../api/types";
import { ErrorState, Loading } from "../../components/States";
import { useAsync } from "../../lib/useAsync";
import { ProfileSetup } from "./ProfileSetup";

export type StudentProfile = NonNullable<Me["student"]>;

const StudentContext = createContext<StudentProfile | null>(null);

/** Profilul de student al contului logat. Disponibil doar în interiorul StudentArea. */
export function useStudent(): StudentProfile {
  const s = useContext(StudentContext);
  if (!s) throw new Error("useStudent trebuie folosit în StudentArea");
  return s;
}

/**
 * Zona studentului: contul vine din Keycloak, dar comenzile au nevoie de un profil de student
 * (telefon, alergii) legat de cont. La prima intrare, profilul se completează aici.
 */
export function StudentArea({ children }: { children: ReactNode }) {
  const me = useAsync(() => api.me(), []);

  if (me.state.kind === "loading") return <Loading label="Se încarcă profilul…" />;
  if (me.state.kind === "error") return <ErrorState error={me.state.error} onRetry={me.reload} />;
  if (!me.state.data.student) return <ProfileSetup me={me.state.data} onDone={me.reload} />;
  return <StudentContext.Provider value={me.state.data.student}>{children}</StudentContext.Provider>;
}
