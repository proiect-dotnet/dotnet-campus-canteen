import { NavLink, Outlet, useLocation } from "react-router-dom";

const ROLES = [
  { to: "/student", label: "Student" },
  { to: "/bucatarie", label: "Bucătărie" },
  { to: "/admin", label: "Admin" },
];

const SUBNAV: Record<string, { to: string; label: string; end?: boolean }[]> = {
  student: [
    { to: "/student", label: "Meniu", end: true },
    { to: "/student/comenzi", label: "Comenzile mele" },
  ],
  bucatarie: [
    { to: "/bucatarie", label: "Comenzi", end: true },
    { to: "/bucatarie/meniu", label: "Meniul zilei" },
  ],
  admin: [
    { to: "/admin", label: "Raport zilnic", end: true },
    { to: "/admin/stoc", label: "Stoc și prognoză" },
  ],
};

export function Layout() {
  const section = useLocation().pathname.split("/")[1] || "student";
  const sub = SUBNAV[section] ?? [];

  return (
    <div className={`app app--${section}`}>
      <a className="skip-link" href="#continut">
        Sari la conținut
      </a>
      <header className="topbar">
        <div className="topbar__inner">
          <p className="brand">
            Cantina <span className="brand__sub">din campus</span>
          </p>
          <nav aria-label="Rol" className="roles">
            {ROLES.map((r) => (
              <NavLink key={r.to} to={r.to} className="roles__item">
                {r.label}
              </NavLink>
            ))}
          </nav>
        </div>
        <p className="demo-note">Demonstrație: rolul se alege de aici, nu există autentificare reală.</p>
      </header>

      {sub.length > 0 && (
        <nav aria-label="Secțiune" className="subnav">
          <div className="subnav__inner">
            {sub.map((s) => (
              <NavLink key={s.to} to={s.to} end={s.end} className="subnav__item">
                {s.label}
              </NavLink>
            ))}
          </div>
        </nav>
      )}

      <main id="continut" className="page" tabIndex={-1}>
        <Outlet />
      </main>
    </div>
  );
}
