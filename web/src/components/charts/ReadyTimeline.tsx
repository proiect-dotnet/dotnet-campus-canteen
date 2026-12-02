import { useEffect, useState } from "react";
import { formatTime } from "../../lib/dates";

/**
 * Estimarea „când e gata comanda" pe o axă de timp: de la confirmare până puțin după capătul
 * intervalului. Banda arată intervalul estimat, linia verticală arată ora curentă.
 */
export function ReadyTimeline({ confirmedAt, from, to }: { confirmedAt: string; from: string; to: string }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const t = window.setInterval(() => setNow(Date.now()), 30_000);
    return () => window.clearInterval(t);
  }, []);

  const start = +new Date(confirmedAt);
  const a = +new Date(from);
  const b = +new Date(to);
  const end = Math.max(b + 4 * 60_000, now + 60_000);
  const pos = (t: number) => `${Math.max(0, Math.min(100, ((t - start) / (end - start)) * 100))}%`;
  const late = now > b;
  const minutesLeft = Math.ceil((b - now) / 60_000);

  return (
    <div className="ready">
      <p className="ready__sentence">
        Gata între <strong className="num">{formatTime(from)}</strong> și <strong className="num">{formatTime(to)}</strong>
      </p>
      <div className="ready__axis" aria-hidden="true">
        <span className="ready__band" style={{ left: pos(a), width: `calc(${pos(b)} - ${pos(a)})` }} />
        <span className="ready__now" style={{ left: pos(now) }}>
          <span className="ready__now-label">acum</span>
        </span>
        <span className="ready__tick ready__tick--start" style={{ left: "0%" }}>
          <span>{formatTime(confirmedAt)}</span>
          <span className="ready__tick-sub">confirmată</span>
        </span>
        {/* o singură etichetă sub bandă: intervalul e scurt, două ore separate s-ar suprapune */}
        <span className="ready__tick ready__tick--range" style={{ left: `calc((${pos(a)} + ${pos(b)}) / 2)` }}>
          <span>
            {formatTime(from)}–{formatTime(to)}
          </span>
          <span className="ready__tick-sub">estimat</span>
        </span>
      </div>
      <p className="ready__note">
        {late
          ? "Durează puțin mai mult decât s-a estimat. Statusul se actualizează singur."
          : minutesLeft > 0
            ? `Cel târziu în aproximativ ${minutesLeft} min. Estimare, nu promisiune.`
            : "Estimare, nu promisiune."}
      </p>
    </div>
  );
}
