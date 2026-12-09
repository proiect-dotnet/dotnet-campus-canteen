import { useEffect, useState } from "react";
import { ApiError, api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { allergenLabel, money } from "../../api/labels";
import { OfferClaimStatus, type LastMinuteOffer } from "../../api/types";
import { Empty, ErrorState, ListSkeleton, Notice } from "../../components/States";
import { formatTime, localDateOf, today } from "../../lib/dates";
import { useAsync } from "../../lib/useAsync";
import { useStudent } from "./StudentArea";

// Oferte de ultim moment: porțiile din comenzile neridicate (NoShow), la preț redus.
// Backend-ul decide totul (cine poate rezerva, când expiră, cine a fost primul); interfața doar arată.

type Gone = "taken" | "expired";

const TAKEN = /already been claimed/i;
const EXPIRED = /no longer available/i;
const ALLERGENS = /contains allergens matching/i;
/** Pe telefon, o listă lungă ar împinge meniul mult în jos: arătăm primele câteva (cele care expiră primele). */
const COLLAPSED_COUNT = 3;

function minutesLeft(expiresAt: string, now: number): number {
  return Math.max(0, Math.ceil((+new Date(expiresAt) - now) / 60_000));
}

function useNow(stepMs: number): number {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), stepMs);
    return () => window.clearInterval(timer);
  }, [stepMs]);
  return now;
}

export function LastMinuteOffers() {
  const student = useStudent();
  const offers = useAsync(() => api.student.offers(), [student.id], 20_000);
  const claims = useAsync(() => api.student.offerClaims(), [student.id], 20_000);
  const now = useNow(15_000);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [ackId, setAckId] = useState<string | null>(null);
  const [gone, setGone] = useState<Record<string, Gone>>({});
  const [showAll, setShowAll] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "warning" | "error"; text: string } | null>(null);
  const myAllergies = new Set(student.allergies ?? []);

  async function reserve(offer: LastMinuteOffer) {
    setBusyId(offer.offerId);
    setNotice(null);
    try {
      await api.student.claimOffer(offer.offerId, ackId === offer.offerId);
      setAckId(null);
      setNotice({
        tone: "success",
        text: `Ai rezervat ${offer.menuItemName} cu ${money(offer.offerPrice, offer.currency)}. Ridic-o de la ghișeu până la ${formatTime(offer.expiresAt)}.`,
      });
      await Promise.all([offers.refresh(), claims.refresh()]);
    } catch (err) {
      const message = err instanceof ApiError ? err.serverMessage : "";
      if (TAKEN.test(message)) {
        setGone((g) => ({ ...g, [offer.offerId]: "taken" }));
        setNotice({ tone: "warning", text: `${offer.menuItemName}: altcineva a rezervat-o deja.` });
      } else if (EXPIRED.test(message)) {
        setGone((g) => ({ ...g, [offer.offerId]: "expired" }));
        setNotice({ tone: "warning", text: `${offer.menuItemName}: oferta a expirat.` });
      } else if (ALLERGENS.test(message)) {
        setAckId(offer.offerId);
        setNotice({ tone: "warning", text: `${errorMessage(err)} Dacă știi ce rezervi, apasă din nou pentru a confirma.` });
      } else {
        setNotice({ tone: "error", text: errorMessage(err) });
      }
    } finally {
      setBusyId(null);
    }
  }

  const myReserved =
    claims.state.kind === "ready"
      ? claims.state.data.filter((c) => c.status === OfferClaimStatus.Reserved && localDateOf(c.claimedAt) === today())
      : [];

  return (
    <section className="offers" aria-labelledby="offers-title">
      <div className="offers__head">
        <h2 id="offers-title" className="h2">
          Oferte de ultim moment
        </h2>
        <p className="hint">Porții gătite, rămase neridicate. Le iei azi, la preț redus, în loc să fie aruncate.</p>
      </div>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      {myReserved.length > 0 && (
        <ul className="offer-reserved" aria-label="Rezervările tale de azi">
          {myReserved.map((c) => (
            <li key={c.claimId}>
              <span className="badge badge--done">✓ Rezervat</span>{" "}
              <strong>
                {c.quantity > 1 ? `${c.quantity}× ` : ""}
                {c.menuItemName}
              </strong>{" "}
              · {money(c.offerPrice, c.currency)} · ridică de la ghișeu
            </li>
          ))}
        </ul>
      )}

      {offers.state.kind === "loading" && <ListSkeleton rows={2} label="Se încarcă ofertele…" />}
      {offers.state.kind === "error" && <ErrorState error={offers.state.error} onRetry={offers.reload} />}
      {offers.state.kind === "ready" && offers.state.data.length === 0 && (
        <Empty title="Nicio ofertă acum.">Apar aici când cineva nu-și ridică comanda.</Empty>
      )}
      {offers.state.kind === "ready" && offers.state.data.length > 0 && (
        <ul className="offer-list">
          {(showAll ? offers.state.data : offers.state.data.slice(0, COLLAPSED_COUNT)).map((offer) => {
            const left = minutesLeft(offer.expiresAt, now);
            const state: Gone | null = gone[offer.offerId] ?? (left === 0 ? "expired" : null);
            const busy = busyId === offer.offerId;
            return (
              <li key={offer.offerId} className={`offer-card ${state ? "offer-card--gone" : ""}`}>
                <div className="offer-card__main">
                  <h3 className="offer-card__name">
                    {offer.quantity > 1 ? `${offer.quantity}× ` : ""}
                    {offer.menuItemName}
                  </h3>
                  <p className="offer-card__prices">
                    <s className="offer-card__old" aria-label={`Preț inițial ${money(offer.originalPrice, offer.currency)}`}>
                      {money(offer.originalPrice, offer.currency)}
                    </s>{" "}
                    <span className="price">{money(offer.offerPrice, offer.currency)}</span>{" "}
                    <span className="badge badge--active">−{offer.discountPercent}%</span>
                  </p>
                  {offer.allergens.length > 0 && (
                    <p className="dish__allergens">
                      Conține:{" "}
                      {offer.allergens.map((a, idx) => (
                        <span key={a}>
                          {idx > 0 && ", "}
                          {myAllergies.has(a) ? (
                            <strong className="dish__allergen--mine">{allergenLabel(a).toLowerCase()} (alergia ta)</strong>
                          ) : (
                            allergenLabel(a).toLowerCase()
                          )}
                        </span>
                      ))}
                    </p>
                  )}
                </div>
                <div className="offer-card__side">
                  {state === "taken" ? (
                    <span className="badge badge--closed">× Luată deja</span>
                  ) : state === "expired" ? (
                    <span className="badge badge--closed">× Expirată</span>
                  ) : (
                    <>
                      <span className={`badge ${left <= 10 ? "badge--soon" : "badge--neutral"}`}>
                        ◷ încă {left} min
                      </span>
                      <button
                        type="button"
                        className="btn btn--secondary btn--small"
                        disabled={busy}
                        onClick={() => reserve(offer)}
                        aria-label={`Rezervă ${offer.menuItemName} cu ${money(offer.offerPrice, offer.currency)}`}
                      >
                        {busy ? "Se rezervă…" : ackId === offer.offerId ? "Confirm și rezerv" : "Rezervă"}
                      </button>
                    </>
                  )}
                </div>
              </li>
            );
          })}
        </ul>
      )}
      {offers.state.kind === "ready" && offers.state.data.length > COLLAPSED_COUNT && (
        <button type="button" className="link offers__more" aria-expanded={showAll} onClick={() => setShowAll((v) => !v)}>
          {showAll ? "Arată mai puține" : `Arată toate ofertele (${offers.state.data.length})`}
        </button>
      )}
    </section>
  );
}
