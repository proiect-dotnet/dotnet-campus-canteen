// Fără autentificare reală: ținem minte în browser doar ID-ul studentului ales.
import type { Guid } from "../api/types";

const KEY = "cantina.studentId";

export function getStudentId(): Guid | null {
  try {
    return localStorage.getItem(KEY);
  } catch {
    return null;
  }
}

export function setStudentId(id: Guid | null) {
  try {
    if (id) localStorage.setItem(KEY, id);
    else localStorage.removeItem(KEY);
  } catch {
    /* fără localStorage: studentul va trebui să se identifice din nou */
  }
}
