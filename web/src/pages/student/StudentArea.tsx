import { createContext, useContext, type ReactNode } from "react";
import { useTranslation } from "react-i18next";
import { api } from "../../api/client";
import type { Me, PenaltyStatus } from "../../api/types";
import { ErrorState, Loading } from "../../components/States";
import { useAsync } from "../../lib/useAsync";
import { ProfileSetup } from "./ProfileSetup";

export type StudentProfile = NonNullable<Me["student"]>;

export interface PenaltyContextValue {
  penalty: PenaltyStatus | null;
  loading: boolean;
  refreshPenalty: () => Promise<void>;
}

const StudentContext = createContext<StudentProfile | null>(null);
const RefreshStudentContext = createContext<() => Promise<void>>(async () => {});
const PenaltyContext = createContext<PenaltyContextValue | null>(null);

/** Profilul de student al contului logat. Disponibil doar în interiorul StudentArea. */
export function useStudent(): StudentProfile {
  const s = useContext(StudentContext);
  if (!s) throw new Error("useStudent trebuie folosit în StudentArea");
  return s;
}

export function useRefreshStudent(): () => Promise<void> {
  return useContext(RefreshStudentContext);
}

/** Statusul de penalizare (NoShow în ultimele 30 de zile) pentru studentul logat. */
export function usePenalty(): PenaltyContextValue {
  const p = useContext(PenaltyContext);
  if (!p) throw new Error("usePenalty trebuie folosit în StudentArea");
  return p;
}

function StudentShell({
  student,
  refreshStudent,
  children,
}: {
  student: StudentProfile;
  refreshStudent: () => Promise<void>;
  children: ReactNode;
}) {
  // Reîmprospătăm la 15 s și la cerere (ex. când POST /me/orders întoarce StudentSuspendedDueToNoShows).
  const penaltyState = useAsync(
    () => api.student.penaltyStatus().catch(() => null),
    [student.id],
    15_000,
  );

  const penaltyValue: PenaltyContextValue = {
    penalty: penaltyState.state.kind === "ready" ? penaltyState.state.data : null,
    loading: penaltyState.state.kind === "loading",
    refreshPenalty: penaltyState.refresh,
  };

  return (
    <StudentContext.Provider value={student}>
      <RefreshStudentContext.Provider value={refreshStudent}>
        <PenaltyContext.Provider value={penaltyValue}>{children}</PenaltyContext.Provider>
      </RefreshStudentContext.Provider>
    </StudentContext.Provider>
  );
}

/**
 * Zona studentului: contul vine din Keycloak, dar comenzile au nevoie de un profil de student
 * (telefon, alergii) legat de cont. La prima intrare, profilul se completează aici.
 */
export function StudentArea({ children }: { children: ReactNode }) {
  const { t } = useTranslation();
  const me = useAsync(() => api.me(), []);

  if (me.state.kind === "loading") return <Loading label={t("profile.loadingProfile")} />;
  if (me.state.kind === "error") return <ErrorState error={me.state.error} onRetry={me.reload} />;
  if (!me.state.data.student) return <ProfileSetup me={me.state.data} onDone={me.reload} />;
  return (
    <StudentShell student={me.state.data.student} refreshStudent={me.refresh}>
      {children}
    </StudentShell>
  );
}
