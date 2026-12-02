import { Link } from "react-router-dom";
import { api } from "../../api/client";
import { money } from "../../api/labels";
import { Empty, ErrorState, Loading } from "../../components/States";
import { StatusBadge } from "../../components/Status";
import { formatTime, friendlyDay, localDateOf } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";
import { Identify } from "./Identify";

export function MyOrders({ studentId, onIdentified }: { studentId: string | null; onIdentified: (id: string) => void }) {
  const data = useAsync(async () => {
    if (!studentId) return null;
    const [orders, items] = await Promise.all([api.student.orders(studentId), api.student.menuItems()]);
    const names = new Map(items.map((i) => [i.id, i.name]));
    const sorted = [...orders].sort((a, b) => +new Date(b.pickupWindow.start) - +new Date(a.pickupWindow.start));
    return { orders: sorted, names };
  }, [studentId], 15_000);

  if (!studentId) return <Identify onIdentified={onIdentified} />;
  const names = data.state.kind === "ready" && data.state.data ? data.state.data.names : new Map<string, string>();

  return (
    <section className="narrow">
      <h1 className="h1">Comenzile mele</h1>
      {data.state.kind === "loading" && <Loading />}
      {data.state.kind === "error" && <ErrorState error={data.state.error} onRetry={data.reload} />}
      {data.state.kind === "ready" && data.state.data && data.state.data.orders.length === 0 && (
        <Empty title="Nu ai nicio comandă încă.">
          <Link to="/student" className="link">
            Vezi meniul
          </Link>
        </Empty>
      )}
      {data.state.kind === "ready" && data.state.data && data.state.data.orders.length > 0 && (
        <ul className="order-list">
          {data.state.data.orders.map((o) => {
            const summary = o.lines.map((l) => `${l.quantity}× ${names.get(l.menuItemId) ?? "fel"}`).join(", ");
            return (
              <li key={o.id}>
                <Link to={`/student/comanda/${o.id}`} className="order-row">
                  <span className="order-row__when">
                    <span className="order-row__day">{friendlyDay(localDateOf(o.pickupWindow.start))}</span>
                    <span className="num">{formatTime(o.pickupWindow.start)}</span>
                  </span>
                  <span className="order-row__what">{summary}</span>
                  <span className="order-row__meta">
                    <StatusBadge status={o.status} />
                    <span className="num">{money(o.total.value, o.total.currency)}</span>
                  </span>
                </Link>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}
