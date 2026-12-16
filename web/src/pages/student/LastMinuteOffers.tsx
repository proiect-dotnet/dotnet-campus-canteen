import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { useNavigate } from "react-router-dom";
import { ApiError, api } from "../../api/client";
import { errorMessage } from "../../api/errors";
import { allergenLabel } from "../../api/labels";
import { PaymentMethod, type LastMinuteOffer } from "../../api/types";
import { Empty, ErrorState, ListSkeleton, Notice } from "../../components/States";
import { useMoney } from "../../i18n/DisplaySettings";
import { useAsync } from "../../lib/useAsync";
import { useStudent } from "./StudentArea";

// Oferte de ultim moment: porțiile din comenzile neridicate (NoShow), la preț redus.
// Revendicarea unei oferte creează o COMANDĂ reală care trece prin aceeași poartă de plată ca o
// comandă normală (numerar → Plasată; card → ecranul de plată). Comanda apare apoi în „Comenzile
// mele" cu număr/cod de ridicare, la fel ca orice altă comandă.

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
  const { t } = useTranslation();
  const money = useMoney();
  const student = useStudent();
  const navigate = useNavigate();
  const offers = useAsync(() => api.student.offers(), [student.id], 20_000);
  const now = useNow(15_000);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [ackId, setAckId] = useState<string | null>(null);
  // Metoda de plată aleasă per ofertă (implicit numerar, la fel ca la checkout-ul din meniu).
  const [method, setMethod] = useState<Record<string, PaymentMethod>>({});
  const [gone, setGone] = useState<Record<string, Gone>>({});
  const [showAll, setShowAll] = useState(false);
  const [notice, setNotice] = useState<{ tone: "success" | "warning" | "error"; text: string } | null>(null);
  const myAllergies = new Set(student.allergies ?? []);

  function methodFor(offerId: string): PaymentMethod {
    return method[offerId] ?? PaymentMethod.Cash;
  }

  async function claim(offer: LastMinuteOffer) {
    const chosenMethod = methodFor(offer.offerId);
    setBusyId(offer.offerId);
    setNotice(null);
    try {
      const created = await api.student.claimOffer(offer.offerId, ackId === offer.offerId, chosenMethod);
      setAckId(null);
      if (chosenMethod === PaymentMethod.Card) {
        // Comanda e în AwaitingPayment: mergem la ecranul de plată cu rezultatul creării (inclusiv
        // client secret-ul Stripe), exact ca la o comandă normală de la StudentMenu.
        navigate(`/student/plata/${created.id}`, { state: { created } });
      } else {
        navigate(`/student/comanda/${created.id}`, { state: { justPlaced: true, paidCash: true } });
      }
    } catch (err) {
      const message = err instanceof ApiError ? err.serverMessage : "";
      if (TAKEN.test(message)) {
        setGone((g) => ({ ...g, [offer.offerId]: "taken" }));
        setNotice({ tone: "warning", text: t("offers.takenNotice", { name: offer.menuItemName }) });
      } else if (EXPIRED.test(message)) {
        setGone((g) => ({ ...g, [offer.offerId]: "expired" }));
        setNotice({ tone: "warning", text: t("offers.expiredNotice", { name: offer.menuItemName }) });
      } else if (ALLERGENS.test(message)) {
        setAckId(offer.offerId);
        setNotice({ tone: "warning", text: t("offers.allergenConfirm", { message: errorMessage(err) }) });
      } else {
        setNotice({ tone: "error", text: errorMessage(err) });
      }
      setBusyId(null);
    }
  }

  return (
    <section className="offers" aria-labelledby="offers-title">
      <div className="offers__head">
        <h2 id="offers-title" className="h2">
          {t("offers.title")}
        </h2>
        <p className="hint">{t("offers.hint")}</p>
      </div>

      {notice && (
        <Notice tone={notice.tone} onClose={() => setNotice(null)}>
          {notice.text}
        </Notice>
      )}

      {offers.state.kind === "loading" && <ListSkeleton rows={2} label={t("offers.loading")} />}
      {offers.state.kind === "error" && <ErrorState error={offers.state.error} onRetry={offers.reload} />}
      {offers.state.kind === "ready" && offers.state.data.length === 0 && (
        <Empty title={t("offers.emptyTitle")}>{t("offers.emptyBody")}</Empty>
      )}
      {offers.state.kind === "ready" && offers.state.data.length > 0 && (
        <ul className="offer-list">
          {(showAll ? offers.state.data : offers.state.data.slice(0, COLLAPSED_COUNT)).map((offer) => {
            const left = minutesLeft(offer.expiresAt, now);
            const state: Gone | null = gone[offer.offerId] ?? (left === 0 ? "expired" : null);
            const busy = busyId === offer.offerId;
            const chosenMethod = methodFor(offer.offerId);
            return (
              <li key={offer.offerId} className={`offer-card ${state ? "offer-card--gone" : ""}`}>
                <div className="offer-card__main">
                  <h3 className="offer-card__name">
                    {offer.quantity > 1 ? `${offer.quantity}× ` : ""}
                    {offer.menuItemName}
                  </h3>
                  <p className="offer-card__prices">
                    <s className="offer-card__old" aria-label={t("offers.originalPriceAria", { price: money(offer.originalPrice, offer.currency) })}>
                      {money(offer.originalPrice, offer.currency)}
                    </s>{" "}
                    <span className="price">{money(offer.offerPrice, offer.currency)}</span>{" "}
                    <span className="badge badge--active">−{offer.discountPercent}%</span>
                  </p>
                  {offer.allergens.length > 0 && (
                    <p className="dish__allergens">
                      {t("offers.contains")}
                      {offer.allergens.map((a, idx) => (
                        <span key={a}>
                          {idx > 0 && ", "}
                          {myAllergies.has(a) ? (
                            <strong className="dish__allergen--mine">{t("offers.yourAllergen", { allergen: allergenLabel(a, t).toLowerCase() })}</strong>
                          ) : (
                            allergenLabel(a, t).toLowerCase()
                          )}
                        </span>
                      ))}
                    </p>
                  )}
                </div>
                <div className="offer-card__side">
                  {state === "taken" ? (
                    <span className="badge badge--closed">{t("offers.takenBadge")}</span>
                  ) : state === "expired" ? (
                    <span className="badge badge--closed">{t("offers.expiredBadge")}</span>
                  ) : (
                    <>
                      <span className={`badge ${left <= 10 ? "badge--soon" : "badge--neutral"}`}>
                        {t("offers.minutesLeft", { count: left })}
                      </span>
                      <div className="offer-card__pay" role="group" aria-label={t("checkout.payWith")}>
                        <button
                          type="button"
                          className={`offer-pay ${chosenMethod === PaymentMethod.Cash ? "is-active" : ""}`}
                          aria-pressed={chosenMethod === PaymentMethod.Cash}
                          disabled={busy}
                          onClick={() => setMethod((m) => ({ ...m, [offer.offerId]: PaymentMethod.Cash }))}
                        >
                          {t("checkout.cash")}
                        </button>
                        <button
                          type="button"
                          className={`offer-pay ${chosenMethod === PaymentMethod.Card ? "is-active" : ""}`}
                          aria-pressed={chosenMethod === PaymentMethod.Card}
                          disabled={busy}
                          onClick={() => setMethod((m) => ({ ...m, [offer.offerId]: PaymentMethod.Card }))}
                        >
                          {t("checkout.card")}
                        </button>
                      </div>
                      <button
                        type="button"
                        className="btn btn--secondary btn--small"
                        disabled={busy}
                        onClick={() => claim(offer)}
                        aria-label={t("offers.claimAria", { name: offer.menuItemName, price: money(offer.offerPrice, offer.currency) })}
                      >
                        {busy
                          ? t("offers.claiming")
                          : ackId === offer.offerId
                            ? t("offers.confirmClaim")
                            : chosenMethod === PaymentMethod.Card
                              ? t("checkout.continueToPayment")
                              : t("offers.claim")}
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
          {showAll ? t("offers.showLess") : t("offers.showAll", { count: offers.state.data.length })}
        </button>
      )}
    </section>
  );
}
