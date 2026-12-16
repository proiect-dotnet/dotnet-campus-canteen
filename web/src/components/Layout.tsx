import { LogOut } from "lucide-react";
import { useTranslation } from "react-i18next";
import { NavLink, Outlet } from "react-router-dom";
import { useAuth } from "../auth/AuthProvider";
import { ROLE, ROLE_LABEL_KEY, type Role } from "../auth/keycloak";
import { LanguageCurrencySwitcher } from "./LanguageCurrencySwitcher";
import { StockAlertBanner } from "./StockAlertBanner";

// Etichetele de navigație sunt chei i18n, traduse la randare.
type NavItem = { to: string; labelKey: string; end?: boolean };

const KITCHEN_NAV: NavItem[] = [
  { to: "/bucatarie", labelKey: "nav.kitchen.orders", end: true },
  { to: "/bucatarie/meniu", labelKey: "nav.kitchen.dailyMenu" },
  { to: "/bucatarie/stoc", labelKey: "nav.kitchen.liveStock" },
  { to: "/bucatarie/cumparaturi", labelKey: "nav.kitchen.shopping" },
  { to: "/bucatarie/feedback", labelKey: "nav.kitchen.dishFeedback" },
];

const NAV: Record<Role, NavItem[][]> = {
  [ROLE.student]: [
    [
      { to: "/student", labelKey: "nav.student.menu", end: true },
      { to: "/student/comenzi", labelKey: "nav.student.myOrders" },
      { to: "/student/puncte", labelKey: "nav.student.loyalty" },
      { to: "/student/profil", labelKey: "nav.student.profile" },
    ],
  ],
  [ROLE.kitchen]: [KITCHEN_NAV],
  // Adminul poate face și munca de bucătărie (politica KitchenStaff îl acceptă), într-un grup separat.
  [ROLE.admin]: [
    [
      { to: "/admin", labelKey: "nav.admin.dailyReport", end: true },
      { to: "/admin/prognoza", labelKey: "nav.admin.forecast" },
      { to: "/admin/stoc", labelKey: "nav.admin.stock" },
      { to: "/admin/produse", labelKey: "nav.admin.products" },
      { to: "/admin/bucatari", labelKey: "nav.admin.cooks" },
      { to: "/admin/setari", labelKey: "nav.admin.settings" },
    ],
    KITCHEN_NAV,
  ],
};

export function Layout() {
  const { t } = useTranslation();
  const { user, logout } = useAuth();
  const role = user?.role ?? null;
  const groups = role ? NAV[role] : [];
  const name = [user?.firstName, user?.lastName].filter(Boolean).join(" ") || user?.username || "";

  return (
    <div className={`app app--${role ?? "none"}`}>
      <a className="skip-link" href="#continut">
        {t("nav.skipToContent")}
      </a>
      <header className="topbar">
        <div className="topbar__inner">
          <p className="brand">
            {t("nav.brand")} <span className="brand__sub">{t("nav.brandSub")}</span>
          </p>
          <div className="topbar__end">
            <LanguageCurrencySwitcher />
            {user && (
              <div className="account">
                <span className="account__who">
                  <span className="account__name">{name}</span>
                  {role && <span className="account__role">{t(ROLE_LABEL_KEY[role])}</span>}
                </span>
                <button type="button" className="btn btn--quiet" onClick={logout}>
                  <LogOut size={16} aria-hidden="true" />
                  {t("nav.logout")}
                </button>
              </div>
            )}
          </div>
        </div>
      </header>

      {groups.length > 0 && (
        <nav aria-label={t("nav.sectionsLabel")} className="subnav">
          <div className="subnav__inner">
            {groups.map((group, gi) => (
              <div key={gi} className="subnav__group">
                {gi > 0 && <span className="subnav__sep">{t("nav.kitchenGroup")}</span>}
                {group.map((s) => (
                  <NavLink key={s.to} to={s.to} end={s.end} className="subnav__item">
                    {t(s.labelKey)}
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
