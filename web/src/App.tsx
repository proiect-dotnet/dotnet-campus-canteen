import { useState } from "react";
import { Navigate, Route, Routes } from "react-router-dom";
import { Layout } from "./components/Layout";
import { getStudentId, setStudentId } from "./lib/session";
import { DailyReport } from "./pages/admin/DailyReport";
import { StockForecast } from "./pages/admin/StockForecast";
import { KitchenBoard } from "./pages/kitchen/KitchenBoard";
import { KitchenMenu } from "./pages/kitchen/KitchenMenu";
import { MyOrders } from "./pages/student/MyOrders";
import { OrderPage } from "./pages/student/OrderPage";
import { StudentHome } from "./pages/student/StudentMenu";

export function App() {
  const [studentId, setId] = useState<string | null>(getStudentId);

  const identify = (id: string | null) => {
    setStudentId(id);
    setId(id);
  };

  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Navigate to="/student" replace />} />
        <Route
          path="/student"
          element={<StudentHome studentId={studentId} onIdentified={identify} onSwitch={() => identify(null)} />}
        />
        <Route path="/student/comenzi" element={<MyOrders studentId={studentId} onIdentified={identify} />} />
        <Route path="/student/comanda/:id" element={<OrderPage />} />
        <Route path="/bucatarie" element={<KitchenBoard />} />
        <Route path="/bucatarie/meniu" element={<KitchenMenu />} />
        <Route path="/admin" element={<DailyReport />} />
        <Route path="/admin/stoc" element={<StockForecast />} />
        <Route path="*" element={<Navigate to="/student" replace />} />
      </Route>
    </Routes>
  );
}
