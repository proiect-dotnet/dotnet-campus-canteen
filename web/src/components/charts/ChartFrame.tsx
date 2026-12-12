import type { ReactNode } from "react";

export interface DataTable {
  caption: string;
  columns: string[];
  rows: (string | number)[][];
}

/**
 * Cadrul comun al fiecărui grafic: titlul spune concluzia, sub el o propoziție „Cum se citește",
 * apoi graficul, o notă de onestitate (estimare / date sintetice) și tabelul cu datele, ascuns implicit.
 */
export function ChartFrame({
  title,
  how,
  estimate = false,
  note,
  table,
  controls,
  children,
}: {
  title: ReactNode;
  how: ReactNode;
  /** true = cifrele sunt estimări, nu date măsurate. */
  estimate?: boolean;
  note?: ReactNode;
  table?: DataTable;
  controls?: ReactNode;
  children: ReactNode;
}) {
  return (
    <figure className="chart-card">
      <figcaption className="chart-card__head">
        <div className="chart-card__titles">
          {estimate && <span className="tag tag--estimate">Estimare</span>}
          <h2 className="chart-card__title">{title}</h2>
          <p className="chart-card__how">
            <span className="chart-card__how-label">Cum se citește:</span> {how}
          </p>
        </div>
        {controls && <div className="chart-card__controls">{controls}</div>}
      </figcaption>

      <div className="chart-card__body">{children}</div>

      {note && <p className="chart-card__note">{note}</p>}

      {table && (
        <details className="chart-card__data">
          <summary>Vezi datele</summary>
          <div className="table-wrap">
            <table className="table">
              <caption className="visually-hidden">{table.caption}</caption>
              <thead>
                <tr>
                  {table.columns.map((c) => (
                    <th key={c} scope="col">
                      {c}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {table.rows.map((row, i) => (
                  <tr key={i}>
                    {row.map((cell, j) => (
                      <td key={j} className={typeof cell === "number" ? "num" : undefined}>
                        {cell}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </details>
      )}
    </figure>
  );
}

/** Schelet de încărcare cu forma graficului, nu un spinner pe tot ecranul. */
export function ChartSkeleton({ label = "Se încarcă graficul…", height = 240 }: { label?: string; height?: number }) {
  return (
    <div className="chart-card chart-card--skeleton" role="status" aria-live="polite">
      <span className="skeleton skeleton--title" />
      <span className="skeleton skeleton--line" />
      <span className="skeleton skeleton--block" style={{ height }} />
      <span className="visually-hidden">{label}</span>
    </div>
  );
}
