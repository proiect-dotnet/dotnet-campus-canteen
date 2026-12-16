// Singurul loc din interfață care vorbește cu API-ul .NET.
// Folosește doar rutele protejate /api/v2 (proxy-ul Vite le trimite la http://localhost:5119).
// Fiecare cerere poartă token-ul Keycloak în antetul Authorization; ID-ul studentului
// nu se trimite niciodată din browser: backend-ul îl ia din token (/api/v2/me/...).
import type {
  Allergen,
  AdminSettings,
  AdminSettingsUpdate,
  ConfirmPaymentResult,
  CreateOrderResult,
  Currency,
  DailyMenu,
  DailyReport,
  ExchangeRate,
  FoodSavedSummary,
  Guid,
  Ingredient,
  IngredientName,
  KitchenFeedbackResponse,
  KitchenOfferClaim,
  LastMinuteOffer,
  LoyaltyAccount,
  Me,
  MenuItem,
  MenuItemForecast,
  MenuSuggestion,
  OfferClaim,
  Order,
  OrderFeedbackResponse,
  OrderForecastDay,
  OrderHistoryDay,
  PenaltyStatus,
  PickupRecommendation,
  PickupWindow,
  PickupWindowCapacity,
  MenuItemRatings,
  ProcessExpiredResponse,
  ShoppingList,
  StockAlerts,
  ReadyTime,
  StatusChange,
  Stock,
  StockNeeds,
} from "./types";
// PaymentMethod is a runtime const object (not just a type), so it needs a value import to be
// used as a default argument.
import { PaymentMethod } from "./types";

const BASE = "/api/v2";

/** Eroare HTTP: `status` 0 înseamnă că serverul nu a răspuns deloc. */
export class ApiError extends Error {
  constructor(
    public readonly status: number,
    /** Mesajul tehnic (engleză) trimis de backend. Nu se afișează direct. */
    public readonly serverMessage: string,
  ) {
    super(serverMessage);
    this.name = "ApiError";
  }
}

interface AuthBridge {
  getToken: () => Promise<string | null>;
  onUnauthorized: () => void;
}

let auth: AuthBridge = { getToken: async () => null, onUnauthorized: () => { } };

/** Legătura cu sesiunea; o setează AuthProvider. */
export function connectAuth(bridge: AuthBridge) {
  auth = bridge;
}

/** Token-ul curent (reînnoit dacă e nevoie), pentru conexiunile SignalR din realtime/. */
export function accessToken(): Promise<string | null> {
  return auth.getToken();
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const token = await auth.getToken();
  if (!token) {
    auth.onUnauthorized();
    throw new ApiError(401, "Session expired");
  }

  const headers: Record<string, string> = { Authorization: `Bearer ${token}` };
  if (body !== undefined) headers["Content-Type"] = "application/json";

  // Rutele încep de obicei cu „/" și primesc prefixul /api/v2; o rută care își dă singură
  // prefixul /api/ (ex. endpoint-urile /api/v1) e lăsată neatinsă.
  const url = path.startsWith("/api/") ? path : BASE + path;

  let res: Response;
  try {
    res = await fetch(url, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  } catch {
    throw new ApiError(0, "Network error");
  }

  if (res.status === 401) {
    auth.onUnauthorized();
    throw new ApiError(401, "Unauthorized");
  }
  if (res.status === 204) return undefined as T;

  const text = await res.text();
  // Când API-ul .NET e oprit, proxy-ul Vite răspunde cu 5xx și corp gol.
  if (res.status >= 500 && text.trim() === "") throw new ApiError(0, "API unreachable");
  if (!res.ok) {
    // Backend-ul întoarce erorile ca un string JSON simplu; pentru JSON invalid poate întoarce
    // un stack trace, de aceea păstrăm doar primul rând.
    let message = text;
    try {
      const parsed: unknown = JSON.parse(text);
      if (typeof parsed === "string") message = parsed;
    } catch {
      message = text.split("\n")[0] ?? "";
    }
    throw new ApiError(res.status, message);
  }
  return (text ? JSON.parse(text) : undefined) as T;
}

const get = <T>(path: string) => request<T>("GET", path);
const post = <T>(path: string, body?: unknown) => request<T>("POST", path, body);
const put = <T>(path: string, body?: unknown) => request<T>("PUT", path, body);
const patch = <T>(path: string, body?: unknown) => request<T>("PATCH", path, body);
const del = <T>(path: string) => request<T>("DELETE", path);

/**
 * GET fără token, pentru endpoint-urile anonime (ex. /api/v1/exchange-rate).
 * Rutele /api/ sunt lăsate neatinse, ca și în `request`.
 */
async function getAnonymous<T>(path: string): Promise<T> {
  const url = path.startsWith("/api/") ? path : BASE + path;
  let res: Response;
  try {
    res = await fetch(url, { method: "GET" });
  } catch {
    throw new ApiError(0, "Network error");
  }
  const text = await res.text();
  if (res.status >= 500 && text.trim() === "") throw new ApiError(0, "API unreachable");
  if (!res.ok) throw new ApiError(res.status, text.split("\n")[0] ?? "");
  return (text ? JSON.parse(text) : undefined) as T;
}

/**
 * O comandă nouă. `paymentMethod` e opțional: lipsa lui înseamnă numerar (Cash=0, ca pe backend).
 * E un NUMĂR pe fir (0 numerar, 1 card), la fel ca OrderStatus/Currency. ID-ul studentului NU se
 * trimite: endpoint-ul /me/orders îl ia din token.
 */
export interface NewOrder {
  pickupWindow: PickupWindow;
  lines: { menuItemId: Guid; quantity: number }[];
  acknowledgeAllergens?: boolean;
  paymentMethod?: PaymentMethod;
  /** Cod de recompensă de fidelizare (opțional): backend-ul scade punctele și aplică reducerea. */
  rewardCode?: string;
}

export interface NewMenuItem {
  name: string;
  price: number;
  currency: Currency;
  description?: string;
  ingredients: Ingredient[];
  customAllergens?: string[];
  dietaryTags?: string[];
}

export interface UpdateMenuItemInput {
  name: string;
  price: number;
  currency?: Currency;
  description?: string | null;
  ingredients?: Ingredient[];
  customAllergens?: string[];
  dietaryTags?: string[];
}

export const api = {
  /** Contul logat (orice rol). `student` e null până când studentul își completează profilul. */
  me: () => get<Me>(`/me`),

  /** Cursul de schimb EUR→RON (GET /api/v1/exchange-rate, anonim). Folosit doar pentru afișare. */
  exchangeRate: () => getAnonymous<ExchangeRate>(`/api/v1/exchange-rate`),

  student: {
    createProfile: (phoneNumber: string, allergies: Allergen[], customAllergies: string[] = []) =>
      post<{ studentId: Guid }>(`/me/profile`, { phoneNumber, allergies, customAllergies }),
    updateProfile: (phoneNumber: string, allergies: Allergen[], customAllergies: string[]) =>
      put<{ studentId: Guid; phoneNumber: string; allergies: Allergen[]; customAllergies: string[] }>(`/me/profile`, {
        phoneNumber,
        allergies,
        customAllergies,
      }),
    penaltyStatus: () => get<PenaltyStatus>(`/me/penalty-status`),
    orders: () => get<Order[]>(`/me/orders`),
    order: (id: Guid) => get<Order>(`/me/orders/${id}`),
    readyTime: (id: Guid) => get<ReadyTime>(`/me/orders/${id}/ready-time`),
    cancel: (id: Guid) => post<Order>(`/me/orders/${id}/cancel`),
    submitFeedback: (orderId: Guid, score: number, comment?: string) =>
      post<OrderFeedbackResponse>(`/me/orders/${orderId}/feedback`, { score, comment: comment?.trim() || null }),
    /**
     * Plasează o comandă prin POST /api/v2/me/orders (studentul vine din token). `paymentMethod`
     * e opțional (implicit numerar pe backend); pentru plata la card întoarce AwaitingPayment +
     * `paymentReference` + secretul Stripe (`paymentClientSecret`, null la numerar / provider Fake).
     */
    placeOrder: (order: NewOrder) =>
      post<CreateOrderResult>(`/me/orders`, {
        pickupWindow: order.pickupWindow,
        lines: order.lines,
        acknowledgeAllergens: order.acknowledgeAllergens ?? false,
        ...(order.paymentMethod !== undefined ? { paymentMethod: order.paymentMethod } : {}),
        ...(order.rewardCode ? { rewardCode: order.rewardCode } : {}),
      }),
    /** Cardul de fidelitate: sold, nivel, catalog de recompense și ultimele mișcări din registru. */
    loyalty: () => get<LoyaltyAccount>(`/me/loyalty`),
    /**
     * Confirmă plata unei comenzi la card (POST /api/v1/payments/orders/{id}/confirm). Calea
     * reală Stripe NU folosește asta: webhook-ul backend-ului confirmă după ce Stripe.js
     * finalizează în browser. Se folosește doar pentru providerul Fake (demo fără chei Stripe).
     */
    confirmPayment: (orderId: Guid) =>
      post<ConfirmPaymentResult>(`/api/v1/payments/orders/${orderId}/confirm`),
    menuItems: () => get<MenuItem[]>(`/student/menuitem`),
    dailyMenuByDate: (date: string) => get<DailyMenu>(`/student/dailymenus/date/${date}`),
    pickupWindows: (date: string) => get<PickupWindowCapacity[]>(`/menus/${date}/pickup-windows`),
    /** Coșul se trimite ca listă de porții: un ID repetat de câte ori e comandat. */
    pickupRecommendation: (date: string, menuItemIds: Guid[]) =>
      get<PickupRecommendation>(
        `/menus/${date}/pickup-windows/recommendation` +
        (menuItemIds.length ? `?${menuItemIds.map((id) => `menuItemIds=${id}`).join("&")}` : ""),
      ),
    offers: () => get<LastMinuteOffer[]>(`/me/offers`),
    /**
     * Revendică o ofertă de ultim moment. Oferta devine o COMANDĂ reală care trece prin aceeași
     * poartă de plată ca o comandă normală: întoarce CreateOrderResult (status + eventual
     * `paymentClientSecret` pentru card). `paymentMethod` e un NUMĂR pe fir (0 numerar, 1 card),
     * implicit numerar pe backend.
     */
    claimOffer: (offerId: Guid, acknowledgeAllergens = false, paymentMethod: PaymentMethod = PaymentMethod.Cash) =>
      post<CreateOrderResult>(`/me/offers/${offerId}/claim`, { acknowledgeAllergens, paymentMethod }),
    offerClaims: () => get<OfferClaim[]>(`/me/offer-claims`),
  },

  kitchen: {
    orders: () => get<Order[]>(`/kitchen/orders`),
    menuItems: () => get<MenuItem[]>(`/kitchen/menuitem`),
    confirm: (id: Guid) => post<ReadyTime>(`/kitchen/orders/${id}/confirm`),
    ready: (id: Guid) => post<StatusChange>(`/kitchen/orders/${id}/ready`),
    pickedUp: (id: Guid) => post<StatusChange>(`/kitchen/orders/${id}/picked-up`),
    noShow: (id: Guid) => post<StatusChange>(`/kitchen/orders/${id}/no-show`),
    processExpired: () => post<ProcessExpiredResponse>(`/kitchen/orders/process-expired`),
    suggestion: (date: string, size: number) =>
      get<MenuSuggestion>(`/kitchen/dailymenus/suggestion?date=${date}&size=${size}`),
    dailyMenuByDate: (date: string) => get<DailyMenu>(`/kitchen/dailymenus/date/${date}`),
    createDailyMenu: (date: string) => post<{ id: Guid }>(`/kitchen/dailymenus`, { date }),
    addToMenu: (menuId: Guid, menuItemId: Guid) =>
      post<{ dailyMenuId: Guid; menuItemId: Guid }>(`/kitchen/dailymenus/${menuId}/menuitems`, { menuItemId }),
    removeFromMenu: (menuId: Guid, menuItemId: Guid) => del<void>(`/kitchen/dailymenus/${menuId}/menuitems/${menuItemId}`),
    offerClaims: () => get<KitchenOfferClaim[]>(`/kitchen/offer-claims`),
    offerClaimPickedUp: (claimId: Guid) => post<unknown>(`/kitchen/offer-claims/${claimId}/picked-up`),
    feedback: (limit = 10) => get<KitchenFeedbackResponse>(`/kitchen/feedback?limit=${limit}`),
  },

  /** Prognozele sunt pe grupul de bucătărie (KitchenStaff, iar adminul e inclus). */
  forecast: {
    history: (days: number) => get<OrderHistoryDay[]>(`/kitchen/forecast/orders/history?days=${days}`),
    orders: (days: number) => get<OrderForecastDay[]>(`/kitchen/forecast/orders?days=${days}`),
    menuItems: (days: number) => get<MenuItemForecast[]>(`/kitchen/forecast/menuitems?days=${days}`),
    stockNeeds: (days: number) => get<StockNeeds>(`/kitchen/forecast/stock-needs?days=${days}`),
  },

  admin: {
    dailyReport: (date: string) => get<DailyReport>(`/admin/reports/daily?date=${date}`),
    foodSaved: (date: string) => get<FoodSavedSummary>(`/admin/reports/food-saved?date=${date}`),
    stocks: () => get<Stock[]>(`/kitchen/stocks`),
    setStock: (ingredient: IngredientName, quantity: number) =>
      put<{ ingredient: number; quantity: number }>(`/kitchen/stocks/${ingredient}`, { quantity }),
    createMenuItem: (item: NewMenuItem) => post<{ id: Guid }>(`/kitchen/menuitem`, { ...item, imgUrl: "" }),
    updateMenuItem: (id: Guid, item: UpdateMenuItemInput) => put<unknown>(`/kitchen/menuitem/${id}`, item),
    setMenuItemPrice: (id: Guid, price: number, currency: Currency) =>
      patch<unknown>(`/kitchen/menuitem/${id}/price`, { price, currency }),
    deleteMenuItem: (id: Guid) => del<void>(`/kitchen/menuitem/${id}`),
    /** Setările operaționale efective + cheile suprascrise (GET/PUT /api/v1/admin/settings). */
    settings: () => get<AdminSettings>(`/api/v1/admin/settings`),
    updateSettings: (payload: AdminSettingsUpdate) => put<AdminSettings>(`/api/v1/admin/settings`, payload),
  },

  /** Feedback pe feluri (bucătar și admin): note netezite, distribuție, tendință, comentarii anonime. */
  ratings: {
    menuItems: (comments = 3) => get<MenuItemRatings>(`/kitchen/feedback/menuitems?comments=${comments}`),
  },

  /** Alerte de stoc și lista de cumpărături (bucătar și admin). */
  stock: {
    alerts: () => get<StockAlerts>(`/kitchen/stock-alerts`),
    shoppingList: (date: string, marginPercent: number) =>
      get<ShoppingList>(`/kitchen/shopping-list?date=${date}&marginPercent=${marginPercent}`),
    /** CSV-ul cere și el token, deci îl descărcăm ca blob și îl salvăm din browser. */
    shoppingListCsv: (date: string, marginPercent: number) =>
      download(`/kitchen/shopping-list/csv?date=${date}&marginPercent=${marginPercent}`),
  },
};

async function download(path: string): Promise<Blob> {
  const token = await auth.getToken();
  if (!token) {
    auth.onUnauthorized();
    throw new ApiError(401, "Session expired");
  }
  let res: Response;
  try {
    res = await fetch(BASE + path, { headers: { Authorization: `Bearer ${token}` } });
  } catch {
    throw new ApiError(0, "Network error");
  }
  if (res.status === 401) {
    auth.onUnauthorized();
    throw new ApiError(401, "Unauthorized");
  }
  if (!res.ok) throw new ApiError(res.status, (await res.text()).split("\n")[0] ?? "");
  return res.blob();
}
