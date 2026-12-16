import { LogOut } from "lucide-react";
import { NavLink, Outlet } from "react-router-dom";
import { useAuth } from "../auth/AuthProvider";
import { ROLE, ROLE_LABEL, type Role } from "../auth/keycloak";
import { StockAlertBanner } from "./StockAlertBanner";

type NavItem = { to: string; label: string; end?: boolean };

const KITCHEN_NAV: NavItem[] = [
  { to: "/bucatarie", label: "Comenzi", end: true },
  { to: "/bucatarie/meniu", label: "Meniul zilei" },
  { to: "/bucatarie/stoc", label: "Stoc live" },
  { to: "/bucatarie/cumparaturi", label: "Cumpărături" },
  { to: "/bucatarie/feedback", label: "Feedback pe feluri" },
];

const NAV: Record<Role, NavItem[][]> = {
  [ROLE.student]: [
    [
      { to: "/student", label: "Meniu", end: true },
      { to: "/student/comenzi", label: "Comenzile mele" },
      { to: "/student/profil", label: "Profil" },
    ],
  ],
  [ROLE.kitchen]: [KITCHEN_NAV],
  // Adminul poate face și munca de bucătărie (politica KitchenStaff îl acceptă), într-un grup separat.
  [ROLE.admin]: [
    [
      { to: "/admin", label: "Raport zilnic", end: true },
      { to: "/admin/prognoza", label: "Prognoză" },
      { to: "/admin/stoc", label: "Stoc" },
      { to: "/admin/produse", label: "Produse" },
      { to: "/admin/bucatari", label: "Bucătari" },
    ],
    KITCHEN_NAV,
  ],
};

export function Layout() {
  const { user, logout } = useAuth();
  const role = user?.role ?? null;
  const groups = role ? NAV[role] : [];
  const name = [user?.firstName, user?.lastName].filter(Boolean).join(" ") || user?.username || "";

  return (
    <div className={`app app--${role ?? "none"}`}>
      <a className="skip-link" href="#continut">
        Sari la conținut
      </a>
      <header className="topbar">
        <div className="topbar__inner">
          <p className="brand">
            Cantina <span className="brand__sub">din campus</span>
          </p>
          {user && (
            <div className="account">
              <span className="account__who">
                <span className="account__name">{name}</span>
                {role && <span className="account__role">{ROLE_LABEL[role]}</span>}
              </span>
              <button type="button" className="btn btn--quiet" onClick={logout}>
                <LogOut size={16} aria-hidden="true" />
                Ieși din cont
              </button>
            </div>
          )}
        </div>
      </header>

      {groups.length > 0 && (
        <nav aria-label="Secțiuni" className="subnav">
          <div className="subnav__inner">
            {groups.map((group, gi) => (
              <div key={gi} className="subnav__group">
                {gi > 0 && <span className="subnav__sep">Bucătărie</span>}
                {group.map((s) => (
                  <NavLink key={s.to} to={s.to} end={s.end} className="subnav__item">
                    {s.label}
                  </NavLink>
                ))}
              </div>
            ))}
          </div>
        </nav>
      )}

      {(role === ROLE.kitchen || role === ROLE.admin) && <StockAlertBanner />}

      <main id="continut" className="page" tabIndex={-1}>
        <Outlet />
      </main>
    </div>
  );
}
