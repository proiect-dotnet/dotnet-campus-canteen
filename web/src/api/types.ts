// Tipurile oglindesc DTO-urile din Features/ (citite din cod și verificate cu apeluri reale).
// Enum-urile vin ca numere, cu o excepție: StockNeedDto.ingredient vine ca text ("Potato").

export type Guid = string;

/** Domain/Orders/OrderStatus.cs */
export const OrderStatus = {
  Placed: 0,
  Cooking: 1,
  Ready: 2,
  Cancelled: 3,
  PickedUp: 4,
  NoShow: 5,
  AlmostReady: 6,
  // Adăugat la final în enum-ul C# (valoarea 7): o comandă cu plata la card stă aici până
  // când plata e confirmată (prin webhook-ul Stripe sau confirm manual), apoi devine Placed.
  AwaitingPayment: 7,
} as const;
export type OrderStatus = (typeof OrderStatus)[keyof typeof OrderStatus];

/**
 * Domain/Orders/PaymentMethod.cs. Enum serializat ca NUMĂR pe HTTP (ca OrderStatus/Currency):
 * backend-ul nu are un convertor de enum-uri în text pe API, deci trimitem/citim 0 și 1.
 */
export const PaymentMethod = { Cash: 0, Card: 1 } as const;
export type PaymentMethod = (typeof PaymentMethod)[keyof typeof PaymentMethod];

/** Domain/MenuItems/Currency.cs: 0 USD, 1 EUR, 2 RON */
export type Currency = 0 | 1 | 2;

/** GET /api/v1/exchange-rate (anonim). `ronPerEur` = RON pentru 1 EUR; fallback 5.0. */
export interface ExchangeRate {
  base: "EUR";
  quote: "RON";
  ronPerEur: number;
  source: "Live" | "Fallback";
  fetchedAt: string | null;
}

/** Domain/Ingredients/Ingredient.cs (ordinea contează: indexul e valoarea numerică) */
export const INGREDIENT_NAMES = [
  "Potato",
  "Bread",
  "Ketchup",
  "Mayo",
  "Chicken",
  "Cheese",
  "Lettuce",
  "Tomato",
  "Bun",
  "BeefPatty",
  "Egg",
  "Rice",
] as const;
export type IngredientName = (typeof INGREDIENT_NAMES)[number];
export type Ingredient = number;

/** Domain/Allergens/Allergen.cs (ordinea contează: indexul e valoarea numerică) */
export const ALLERGEN_NAMES = [
  "Gluten",
  "Dairy",
  "Eggs",
  "Peanuts",
  "TreeNuts",
  "Soy",
  "Fish",
  "Crustaceans",
  "Molluscs",
  "Celery",
  "Mustard",
  "Sesame",
  "Sulphites",
  "Lupin",
] as const;
export type AllergenName = (typeof ALLERGEN_NAMES)[number];
export type Allergen = number;

/** GET /api/v2/me/penalty-status */
export interface PenaltyStatus {
  isRestricted: boolean;
  noShowCountLast30Days: number;
  restrictedUntil: string | null;
}

export const DIETARY_TAGS = ["Post", "Vegan", "Vegetarian", "Fără lactoză", "Fără gluten"] as const;
export const DIETARY_FILTER_TAGS = ["Post", "Vegan", "Vegetarian", "Fără lactoză"] as const;
export type DietaryTag = (typeof DIETARY_TAGS)[number];

export interface MenuItem {
  id: Guid;
  price: number;
  currency: Currency;
  name: string;
  imgUrl: string;
  description?: string | null;
  ingredients?: Ingredient[] | null;
  ingredientCounts?: Record<IngredientName, number> | null;
  /** Calculați de backend din ingrediente + alergenii declarați explicit. */
  allergens?: Allergen[] | null;
  customAllergens?: string[] | null;
  dietaryTags?: string[] | null;
  averageRating?: number | null;
  ratingCount?: number;
  /** Nota netezită (medie bayesiană); null sub pragul minim de evaluări. Câmp opțional, poate lipsi. */
  smoothedRating?: number | null;
  enoughRatings?: boolean | null;
}

export interface DailyMenu {
  id: Guid;
  menuDate: string; // yyyy-MM-dd
  menuItemIds: Guid[];
}

/** GET /api/v2/me: contul din token + profilul de student legat de el (dacă există). */
export interface Me {
  userId: string;
  username: string | null;
  firstName: string | null;
  lastName: string | null;
  roles: string[];
  student: {
    id: Guid;
    firstName: string;
    lastName: string;
    phoneNumber: string;
    allergies: Allergen[];
    customAllergies?: string[] | null;
  } | null;
}

export interface PickupWindow {
  start: string;
  end: string;
}

/** GET /api/v2/menus/{date}/pickup-windows */
export interface PickupWindowCapacity {
  windowStart: string;
  windowEnd: string;
  bookedCount: number;
  maxCapacity: number;
  remainingSpots: number;
  isFull: boolean;
}

export interface OrderLine {
  menuItemId: Guid;
  quantity: number;
  unitPrice: number;
  currency: Currency;
  removedIngredients?: Ingredient[] | null;
}

export interface OrderFeedbackSummary {
  id: Guid;
  score: number;
  comment: string | null;
  createdAt: string;
}

export interface OrderFeedbackResponse extends OrderFeedbackSummary {
  orderId: Guid;
}

export interface KitchenFeedbackItem {
  id: Guid;
  orderId: Guid;
  studentId: Guid;
  studentName: string;
  score: number;
  comment: string | null;
  createdAt: string;
  menuItemNames: string[];
}

export interface KitchenFeedbackResponse {
  averageScore: number | null;
  totalCount: number;
  items: KitchenFeedbackItem[];
}

export interface Order {
  id: Guid;
  studentId: Guid;
  pickupWindow: PickupWindow;
  status: OrderStatus;
  lines: OrderLine[];
  total: { value: number; currency: Currency };
  /** Metoda de plată aleasă la creare (NUMĂR: 0 numerar, 1 card). Vine în DTO-urile de citire. */
  paymentMethod: PaymentMethod;
  hasFeedback?: boolean;
  feedback?: OrderFeedbackSummary | null;
}

/**
 * Răspunsul la POST /api/v1/orders (CreateOrderResponse). Pentru plata la card întoarce și
 * `paymentReference` + `paymentClientSecret` (secretul Stripe); ambele sunt null la numerar și
 * secretul e null și la card când providerul activ e Fake (nu există nimic de confirmat în browser).
 */
export interface CreateOrderResult {
  id: Guid;
  studentId: Guid;
  pickupWindow: PickupWindow;
  status: OrderStatus;
  lines: OrderLine[];
  total: { value: number; currency: Currency };
  paymentMethod: PaymentMethod;
  paymentReference: string | null;
  paymentClientSecret: string | null;
  /** Reducerea în RON aplicată de recompensa fidelizare (0 dacă nu s-a folosit niciuna). */
  discountAmount: number;
  /** Punctele de fidelitate cheltuite pe această comandă (0 dacă nu s-a folosit niciuna). */
  pointsRedeemed: number;
}

/** Domain/Loyalty/LoyaltyTier.cs: 0 Bronze, 1 Silver, 2 Gold (NUMĂR pe fir, ca celelalte enum-uri). */
export const LoyaltyTier = { Bronze: 0, Silver: 1, Gold: 2 } as const;
export type LoyaltyTier = (typeof LoyaltyTier)[keyof typeof LoyaltyTier];

/** Domain/Loyalty/LoyaltyTransactionType.cs: 0 Earned, 1 Redeemed, 2 Refunded. */
export const LoyaltyTransactionType = { Earned: 0, Redeemed: 1, Refunded: 2 } as const;
export type LoyaltyTransactionType = (typeof LoyaltyTransactionType)[keyof typeof LoyaltyTransactionType];

export interface LoyaltyReward {
  code: string;
  costPoints: number;
  /** Reducerea în RON (moneda canonică a cantinei). */
  discountRon: number;
}

export interface LoyaltyTransaction {
  id: Guid;
  transactionType: LoyaltyTransactionType;
  /** Delta cu semn: pozitiv la Earned/Refunded, negativ la Redeemed. */
  pointsDelta: number;
  description: string | null;
  createdAtUtc: string;
}

/** GET /api/v2/me/loyalty */
export interface LoyaltyAccount {
  pointsBalance: number;
  lifetimeEarnedPoints: number;
  tier: LoyaltyTier;
  /** Multiplicatorul efectiv de câștig (ex. 1.2 la Silver), 1.0 cât timp resetul post-NoShow e activ. */
  effectiveMultiplier: number;
  /** Pragul de puncte pentru nivelul următor, sau null la Gold. */
  nextTierThreshold: number | null;
  /** True cât timp un NoShow a resetat multiplicatorul la 1.0x (până la următoarea ridicare). */
  multiplierResetActive: boolean;
  rewards: LoyaltyReward[];
  transactions: LoyaltyTransaction[];
}

/** POST /api/v1/payments/orders/{orderId}/confirm (ConfirmPaymentResponse). */
export const PaymentStatus = {
  Pending: 0,
  Succeeded: 1,
  Failed: 2,
  Canceled: 3,
  CashDue: 4,
} as const;
export type PaymentStatus = (typeof PaymentStatus)[keyof typeof PaymentStatus];

export interface ConfirmPaymentResult {
  orderId: Guid;
  orderStatus: OrderStatus;
  paymentStatus: PaymentStatus;
}

export interface ReadyTime {
  id: Guid;
  status: OrderStatus;
  confirmedAt: string | null;
  estimatedReadyFrom: string | null;
  estimatedReadyTo: string | null;
}

export interface StatusChange {
  id: Guid;
  status: OrderStatus;
}

export interface ProcessExpiredResponse {
  processedAt: string;
  markedOrderIds: Guid[];
}

export interface SuggestedMenuItem {
  menuItemId: Guid;
  name: string;
  predictedPortions: number;
  reason: string;
}

export interface MenuSuggestion {
  date: string;
  size: number;
  items: SuggestedMenuItem[];
}

export interface DailyReport {
  date: string;
  totalOrders: number;
  totalRevenue: number;
  currency: Currency;
  placedOrdersCount: number;
  cookingOrdersCount: number;
  almostReadyOrdersCount: number;
  readyOrdersCount: number;
  pickedUpOrdersCount: number;
  cancelledOrdersCount: number;
  noShowOrdersCount: number;
  itemsSold: { menuItemId: Guid; name: string; portionsSold: number; revenue: number }[];
}

export interface Stock {
  ingredient: Ingredient;
  quantity: number;
  price: number;
}

/** Istoricul pe care se antrenează prognoza (sintetic): GET /kitchen/forecast/orders/history */
export interface OrderHistoryDay {
  date: string;
  orders: number;
}

/** "ssa" = modelul ML (Singular Spectrum Analysis); "baseline" = aceeași zi de săptămâna trecută. */
export type ForecastMethod = "ssa" | "baseline";

export interface MenuItemForecast {
  menuItemId: Guid;
  name: string;
  method: ForecastMethod;
  forecast: { date: string; predictedPortions: number; lowerBound: number; upperBound: number }[];
}

export interface OrderForecastDay {
  date: string;
  predictedOrders: number;
  lowerBound: number;
  upperBound: number;
}

export interface StockNeeds {
  days: number;
  totalPredictedOrders: number;
  menuItemCount: number;
  ingredients: { ingredient: IngredientName; needed: number; inStock: number; shortage: number }[];
}

// ---------- Oferte de ultim moment (Features/Offers) ----------

/** GET /api/v2/me/offers: o porție dintr-o comandă neridicată, la preț redus. */
export interface LastMinuteOffer {
  offerId: Guid;
  menuItemId: Guid;
  menuItemName: string;
  imgUrl: string | null;
  quantity: number;
  removedIngredients: Ingredient[];
  allergens: Allergen[];
  originalPrice: number;
  offerPrice: number;
  currency: Currency;
  discountPercent: number;
  expiresAt: string;
}

/** Domain/Offers/OfferClaimStatus.cs */
export const OfferClaimStatus = { Reserved: 0, PickedUp: 1 } as const;
export type OfferClaimStatus = (typeof OfferClaimStatus)[keyof typeof OfferClaimStatus];

/** POST /api/v2/me/offers/{offerId}/claim și GET /api/v2/me/offer-claims */
export interface OfferClaim {
  claimId: Guid;
  offerId: Guid;
  menuItemId: Guid;
  menuItemName: string;
  quantity: number;
  originalPrice: number;
  offerPrice: number;
  currency: Currency;
  status: OfferClaimStatus;
  claimedAt: string;
  pickedUpAt: string | null;
}

/** GET /api/v2/kitchen/offer-claims: rezervări care așteaptă la ghișeu. */
export interface KitchenOfferClaim {
  claimId: Guid;
  sourceOrderId: Guid;
  menuItemId: Guid;
  menuItemName: string;
  quantity: number;
  offerPrice: number;
  currency: Currency;
  studentId: Guid;
  studentName: string;
  claimedAt: string;
}

/** GET /api/v2/admin/reports/food-saved */
export interface FoodSavedSummary {
  date: string;
  noShowPortions: number;
  savedPortions: number;
  pickedUpPortions: number;
  wastedPortions: number;
  savedPercent: number;
}

// ---------- Recomandarea de interval (Features/PickupRecommendations) ----------

export type PickupWindowUnavailableReason = "Past" | "NotReadyInTime" | "Full";

export interface PickupWindowLoad {
  windowStart: string;
  windowEnd: string;
  bookedCount: number;
  maxCapacity: number;
  remainingSpots: number;
  loadPercent: number;
  isFull: boolean;
  isAvailable: boolean;
  unavailableReason: PickupWindowUnavailableReason | null;
  isRecommended: boolean;
}

/** GET /api/v2/menus/{date}/pickup-windows/recommendation?menuItemIds=... */
export interface PickupRecommendation {
  date: string;
  estimatedPreparationMinutes: number;
  earliestReadyAt: string;
  windows: PickupWindowLoad[];
  recommended: PickupWindowLoad | null;
  reason: string;
}

// ---------- Feedback pe feluri (Features/Feedback) ----------

/** 0 stabil, 1 în creștere, 2 în scădere. */
export type RatingTrendDirection = 0 | 1 | 2;

export interface MenuItemRating {
  menuItemId: Guid;
  name: string;
  ratingCount: number;
  /** null sub pragul minim de evaluări */
  smoothedRating: number | null;
  enoughRatings: boolean;
  /** [nota 1, nota 2, nota 3, nota 4, nota 5] */
  distribution: number[];
  trend: {
    recentAverage: number;
    recentCount: number;
    previousAverage: number;
    previousCount: number;
    direction: RatingTrendDirection;
  } | null;
  /** fără nume sau id de student */
  recentComments: { score: number; comment: string; createdAt: string }[];
}

export interface MenuItemRatings {
  minRatings: number;
  priorMean: number;
  trendWindowDays: number;
  totalRatings: number;
  items: MenuItemRating[];
}

// ---------- Alerte de stoc și lista de cumpărături (Features/StockAlerts) ----------

/** 0 ajunge, 1 atenție, 2 nu ajunge. */
export type StockLevel = 0 | 1 | 2;

export interface IngredientRisk {
  ingredient: IngredientName;
  inStock: number;
  needed: number;
  missing: number;
  level: StockLevel;
}

export interface StockAlerts {
  /** ziua pentru care se compară (mâine) */
  date: string;
  evaluatedAt: string;
  warningMarginPercent: number;
  usesPublishedMenu: boolean;
  menuItemCount: number;
  predictedPortions: number;
  orderedPortions: number;
  items: IngredientRisk[];
  active: { ingredient: IngredientName; level: StockLevel; since: string }[];
}

/** Mesajul SignalR „StockAlertChanged" de pe /hubs/stock. */
export interface StockAlertChange {
  ingredient: IngredientName;
  level: StockLevel;
  previousLevel: StockLevel;
  inStock: number;
  needed: number;
  missing: number;
  resolved: boolean;
  occurredAt: string;
}

// ---------- Setări operaționale (Features/Admin/Settings, GET/PUT /api/v1/admin/settings) ----------
// Documentul „efectiv": valorile aplicate acum (override din store sau, în lipsa lui, implicitul din appsettings.json).
// La PUT, fiecare secțiune și câmp e opțional: trimitem doar ce schimbăm, restul rămâne la valoarea efectivă curentă.

export interface PickupWindowSettings {
  maxOrdersPerWindow: number;
}

export interface OrdersSettings {
  orderCutoffHour: number;
  orderCutoffMinute: number;
}

export interface ReadyTimeSettings {
  almostReadyThresholdMinutes: number;
  backgroundCheckEnabled: boolean;
  backgroundCheckIntervalSeconds: number;
}

export interface LastMinuteOffersSettings {
  discountPercent: number;
  offerDurationMinutes: number;
}

export interface NoShowPenaltySettings {
  noShowThreshold: number;
  lookbackWindowDays: number;
  penaltyDurationDays: number;
}

export interface DataSeedingSettings {
  lunchHours: number[];
  dinnerHours: number[];
  slotMinutes: number[];
}

/** GET /api/v1/admin/settings: documentul efectiv + cheile care sunt acum suprascrise. */
export interface AdminSettings {
  pickupWindow: PickupWindowSettings;
  orders: OrdersSettings;
  readyTime: ReadyTimeSettings;
  lastMinuteOffers: LastMinuteOffersSettings;
  noShowPenalty: NoShowPenaltySettings;
  dataSeeding: DataSeedingSettings;
  /** Cheile „Secțiune:Câmp" suprascrise acum (prezent = override activ; absent = implicit din appsettings.json). */
  overriddenKeys: string[];
}

/** PUT /api/v1/admin/settings: document întreg cu totul opțional (trimiți doar ce schimbi). */
export interface AdminSettingsUpdate {
  pickupWindow?: Partial<PickupWindowSettings> | null;
  orders?: Partial<OrdersSettings> | null;
  readyTime?: Partial<ReadyTimeSettings> | null;
  lastMinuteOffers?: Partial<LastMinuteOffersSettings> | null;
  noShowPenalty?: Partial<NoShowPenaltySettings> | null;
  dataSeeding?: Partial<DataSeedingSettings> | null;
}

export interface ShoppingList {
  date: string;
  marginPercent: number;
  usesPublishedMenu: boolean;
  menuItemCount: number;
  predictedPortions: number;
  orderedPortions: number;
  totalEstimatedCost: number;
  items: {
    ingredient: IngredientName;
    needed: number;
    neededWithMargin: number;
    inStock: number;
    toBuy: number;
    unitPrice: number;
    estimatedCost: number;
  }[];
}
