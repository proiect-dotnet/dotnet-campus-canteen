import { ArrowDownRight, ArrowRight, ArrowUpRight } from "lucide-react";
import { api } from "../../api/client";
import type { MenuItemRating, MenuItemRatings } from "../../api/types";
import { BarList } from "../../components/charts/BarList";
import { ChartFrame, ChartSkeleton } from "../../components/charts/ChartFrame";
import { Empty, ErrorState } from "../../components/States";
import { formatTime, friendlyDay, localDateOf } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";
import "../../styles/live.css";

const one = (v: number) => v.toLocaleString("ro-RO", { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const ratings = (n: number) => (n === 1 ? "1 evaluare" : `${n} evaluări`);

/** „Feedback pe feluri": notele netezite, distribuția, tendința și ultimele comentarii (anonime). */
export function DishFeedbackPage() {
  const data = useAsync(() => api.ratings.menuItems(3), []);

  return (
    <section className="stack">
      <div className="toolbar">
        <div>
          <h1 className="h1">Feedback pe feluri</h1>
          <p className="refresh-note">Notele date de studenți comenzilor ridicate, adunate pe fiecare fel.</p>
        </div>
      </div>

      {data.state.kind === "loading" && <ChartSkeleton label="Se încarcă notele…" height={320} />}
      {data.state.kind === "error" && <ErrorState error={data.state.error} onRetry={data.reload} />}
      {data.state.kind === "ready" && <Ratings data={data.state.data} />}
    </section>
  );
}

function Ratings({ data }: { data: MenuItemRatings }) {
  if (data.totalRatings === 0)
    return <Empty title="Încă nu există evaluări.">Notele apar aici după ce studenții evaluează comenzile ridicate.</Empty>;

  const rated = data.items.filter((i) => i.enoughRatings && i.smoothedRating !== null);
  const few = data.items.filter((i) => !i.enoughRatings && i.ratingCount > 0);
  const withComments = data.items.filter((i) => i.recentComments.length > 0);
  const best = rated[0];
  const worst = rated[rated.length - 1];

  const title =
    rated.length === 0
      ? `Niciun fel nu are încă cel puțin ${data.minRatings} evaluări`
      : rated.length === 1
        ? `${best.name} are nota ${one(best.smoothedRating!)} din 5`
        : `${best.name} are cea mai bună notă (${one(best.smoothedRating!)}), ${worst.name} cea mai mică (${one(worst.smoothedRating!)})`;

  return (
    <>
      <ChartFrame
        title={title}
        how={`fiecare bară e nota netezită a unui fel, pe o scară de la 1 la 5; lângă nume scrie câte evaluări are și cum s-a schimbat nota în ultimele ${data.trendWindowDays} zile.`}
        note={
          <>
            Nota unei comenzi se atribuie fiecărui fel din comandă, deci un fel slab poate trage în jos și felurile bune din aceeași comandă. Nota e
            „netezită": pornește de la {one(data.priorMean)} și se apropie de media reală pe măsură ce vin evaluări, ca un fel cu o singură notă să nu
            ajungă artificial primul sau ultimul. Felurile cu mai puțin de {data.minRatings} evaluări nu primesc notă.
          </>
        }
        table={{
          caption: "Notele pe feluri",
          columns: ["Fel", "Nota netezită", "Evaluări", "Nota 1", "Nota 2", "Nota 3", "Nota 4", "Nota 5", "Tendință"],
          rows: data.items
            .filter((i) => i.ratingCount > 0)
            .map((i) => [
              i.name,
              i.smoothedRating !== null ? one(i.smoothedRating) : "prea puține evaluări",
              i.ratingCount,
              ...i.distribution,
              trendText(i, data.trendWindowDays),
            ]),
        }}
      >
        {rated.length === 0 ? (
          <p className="state__body">Notele apar după ce un fel adună {data.minRatings} evaluări.</p>
        ) : (
          <BarList
            label="Nota netezită pe feluri, de la 1 la 5"
            unit="din 5"
            max={5}
            rows={rated.map((i) => ({
              key: i.menuItemId,
              label: i.name,
              value: i.smoothedRating!,
              sub: <RatingSub item={i} days={data.trendWindowDays} />,
            }))}
            format={one}
          />
        )}
      </ChartFrame>

      {few.length > 0 && (
        <section className="section" aria-labelledby="few-title">
          <h2 id="few-title" className="h2">
            Prea puține evaluări
          </h2>
          <ul className="few-list">
            {few.map((i) => (
              <li key={i.menuItemId}>
                <span>{i.name}</span> <span className="muted num">{ratings(i.ratingCount)}</span>
              </li>
            ))}
          </ul>
        </section>
      )}

      {withComments.length > 0 && (
        <section className="section" aria-labelledby="comments-title">
          <h2 id="comments-title" className="h2">
            Ultimele comentarii
          </h2>
          <p className="refresh-note">Comentariile sunt anonime: nu arătăm cine le-a scris.</p>
          <div className="comment-groups">
            {withComments.map((i) => (
              <article key={i.menuItemId} className="comment-group">
                <h3 className="comment-group__title">{i.name}</h3>
                <ul className="comments">
                  {i.recentComments.map((c, idx) => (
                    <li key={idx} className="comment">
                      <span className="badge badge--neutral num">Nota {c.score}</span>
                      {/* React escapează textul: comentariul e afișat ca text simplu, nu ca HTML. */}
                      <p className="comment__text">{c.comment}</p>
                      <span className="comment__when">
                        {friendlyDay(localDateOf(c.createdAt))}, {formatTime(c.createdAt)}
                      </span>
                    </li>
                  ))}
                </ul>
              </article>
            ))}
          </div>
        </section>
      )}
    </>
  );
}

function RatingSub({ item, days }: { item: MenuItemRating; days: number }) {
  return (
    <>
      <span className="num">{ratings(item.ratingCount)}</span>
      {" · "}
      <Distribution values={item.distribution} />
      {item.trend && <TrendLabel item={item} days={days} />}
    </>
  );
}

/** Distribuția 1–5 scrisă ca text („1★ 0 · 2★ 1 …"), deci se citește fără culoare. */
function Distribution({ values }: { values: number[] }) {
  return (
    <span className="dist" aria-label={`Distribuția notelor: ${values.map((v, i) => `nota ${i + 1}: ${v}`).join(", ")}`}>
      {values.map((v, i) => (
        <span key={i} className="dist__cell" aria-hidden="true">
          {i + 1}★<span className="num">{v}</span>
        </span>
      ))}
    </span>
  );
}

function TrendLabel({ item, days }: { item: MenuItemRating; days: number }) {
  const t = item.trend!;
  const Icon = t.direction === 1 ? ArrowUpRight : t.direction === 2 ? ArrowDownRight : ArrowRight;
  return (
    <span className={`trend trend--${t.direction}`}>
      <Icon size={14} aria-hidden="true" />
      {trendText(item, days)}
    </span>
  );
}

function trendText(item: MenuItemRating, days: number): string {
  const t = item.trend;
  if (!t) return "—";
  const word = t.direction === 1 ? "în creștere" : t.direction === 2 ? "în scădere" : "stabilă";
  return `${word} (${one(t.recentAverage)} în ultimele ${days} zile, ${one(t.previousAverage)} înainte)`;
}
