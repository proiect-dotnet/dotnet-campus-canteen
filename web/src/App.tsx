import { Navigate, Route, Routes } from "react-router-dom";
import { useAuth } from "./auth/AuthProvider";
import { ROLE, ROLE_HOME } from "./auth/keycloak";
import { Layout } from "./components/Layout";
import { NoAccess, RequireRole } from "./components/Guards";
import { Loading } from "./components/States";
import { CooksPage } from "./pages/admin/CooksPage";
import { DailyReport } from "./pages/admin/DailyReport";
import { ForecastPage } from "./pages/admin/ForecastPage";
import { ProductsPage } from "./pages/admin/ProductsPage";
import { SettingsPage } from "./pages/admin/SettingsPage";
import { StockPage } from "./pages/admin/StockPage";
import { NoRole, Welcome } from "./pages/auth/Welcome";
import { DishFeedbackPage } from "./pages/kitchen/DishFeedbackPage";
import { KitchenBoard } from "./pages/kitchen/KitchenBoard";
import { KitchenMenu } from "./pages/kitchen/KitchenMenu";
import { ShoppingListPage } from "./pages/kitchen/ShoppingListPage";
import { StockLivePage } from "./pages/kitchen/StockLivePage";
import { LoyaltyPanel } from "./pages/student/LoyaltyPanel";
import { MyOrders } from "./pages/student/MyOrders";
import { OrderPage } from "./pages/student/OrderPage";
import { PaymentPage } from "./pages/student/PaymentPage";
import { StudentArea } from "./pages/student/StudentArea";
import { StudentMenu } from "./pages/student/StudentMenu";
import { StudentProfile } from "./pages/student/StudentProfile";

/** „/" trimite fiecare cont în zona rolului lui; fără sesiune, la pagina de intrare. */
function Home() {
  const { status, user } = useAuth();
  if (status === "loading") return <Loading label="Se verifică sesiunea…" />;
  if (status !== "authenticated" || !user) return <Navigate to="/intra" replace />;
  return <Navigate to={user.role ? ROLE_HOME[user.role] : "/fara-rol"} replace />;
}

export function App() {
  return (
    <Routes>
      <Route path="/intra" element={<Welcome />} />
      <Route element={<Layout />}>
        <Route index element={<Home />} />

        <Route
          path="/student/*"
          element={
            <RequireRole roles={[ROLE.student]}>
              <StudentArea>
                <Routes>
                  <Route index element={<StudentMenu />} />
                  <Route path="comenzi" element={<MyOrders />} />
                  <Route path="puncte" element={<LoyaltyPanel />} />
                  <Route path="comanda/:id" element={<OrderPage />} />
                  <Route path="plata/:id" element={<PaymentPage />} />
                  <Route path="profil" element={<StudentProfile />} />
                  <Route path="*" element={<Navigate to="/student" replace />} />
                </Routes>
              </StudentArea>
            </RequireRole>
          }
        />

        <Route
          path="/bucatarie/*"
          element={
            <RequireRole roles={[ROLE.kitchen, ROLE.admin]}>
              <Routes>
                <Route index element={<KitchenBoard />} />
                <Route path="meniu" element={<KitchenMenu />} />
                <Route path="stoc" element={<StockLivePage />} />
                <Route path="cumparaturi" element={<ShoppingListPage />} />
                <Route path="feedback" element={<DishFeedbackPage />} />
                <Route path="*" element={<Navigate to="/bucatarie" replace />} />
              </Routes>
            </RequireRole>
          }
        />

        <Route
          path="/admin/*"
          element={
            <RequireRole roles={[ROLE.admin]}>
              <Routes>
                <Route index element={<DailyReport />} />
                <Route path="prognoza" element={<ForecastPage />} />
                <Route path="stoc" element={<StockPage />} />
                <Route path="produse" element={<ProductsPage />} />
                <Route path="bucatari" element={<CooksPage />} />
                <Route path="setari" element={<SettingsPage />} />
                <Route path="*" element={<Navigate to="/admin" replace />} />
              </Routes>
            </RequireRole>
          }
        />

        <Route path="/fara-rol" element={<NoRole />} />
        <Route path="/fara-acces" element={<NoAccess />} />
        <Route path="*" element={<Home />} />
      </Route>
    </Routes>
  );
}
