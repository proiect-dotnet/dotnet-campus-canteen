import { useState } from "react";
import { api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { money } from "../../api/labels";
import type { KitchenOfferClaim } from "../../api/types";
import { ErrorState, ListSkeleton, Notice } from "../../components/States";
import { formatTime } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";

/**
 * Ofertele de ultim moment rezervate azi: pentru bucătărie sunt comenzi gata de ridicat
 * (mâncarea e deja gătită). GET /api/v2/kitchen/offer-claims, „Ridicată" → POST .../picked-up.
 */
export function OfferClaimsPanel() {
  const claims = useAsync(() => api.kitchen.offerClaims(), [], 10_000);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [notice, setNotice] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  async function pickedUp(claim: KitchenOfferClaim) {
    setBusyId(claim.claimId);
    setNotice(null);
    try {
      await api.kitchen.offerClaimPickedUp(claim.claimId);
      setNotice({ tone: "success", text: `${claim.menuItemName} pentru ${claim.studentName}: ridicată.` });
    } catch (err) {
      setNotice({ tone: "error", text: `${claim.menuItemName}: ${errorMessage(err)}` });
    } finally {
      await claims.refresh();
      setBusyId(null);
    }
  }

  // Panoul apare doar când are ceva de arătat, ca să nu încarce tabla de comenzi.
  if (claims.state.kind === "ready" && claims.state.data.length === 0 && !notice) return null;

  return (
    <section className="offer-panel" aria-labelledby="offer-panel-title">
      <h2 id="offer-panel-title" className="h2">
        Oferte rezervate · gata de ridicat
      </h2>
      <p className="hint">Porții din comenzi neridicate, rezervate de alți studenți. Nu se mai gătesc și nu scad stocul.</p>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      {claims.state.kind === "loading" && <ListSkeleton rows={1} label="Se încarcă ofertele rezervate…" />}
      {claims.state.kind === "error" && <ErrorState error={claims.state.error} onRetry={claims.reload} />}
      {claims.state.kind === "ready" && claims.state.data.length > 0 && (
        <ul className="offer-panel__list">
          {claims.state.data.map((c) => (
            <li key={c.claimId} className="ticket">
              <div className="ticket__top">
                <span className="badge badge--done">● Gata de ridicat</span>
                <span className="ticket__code">rezervată la {formatTime(c.claimedAt)}</span>
              </div>
              <p>
                <strong className="num">{c.quantity}×</strong> {c.menuItemName} · {money(c.offerPrice, c.currency)}
              </p>
              <p className="hint">Pentru {c.studentName}</p>
              <div className="ticket__actions">
                <button type="button" className="btn btn--primary" disabled={busyId === c.claimId} onClick={() => pickedUp(c)}>
                  {busyId === c.claimId ? "…" : "Ridicată"}
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
