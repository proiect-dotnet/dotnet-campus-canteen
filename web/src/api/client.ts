// Singurul loc din interfață care vorbește cu API-ul .NET.
// Folosește doar rutele protejate /api/v2 (proxy-ul Vite le trimite la http://localhost:5119).
// Fiecare cerere poartă token-ul Keycloak în antetul Authorization; ID-ul studentului
// nu se trimite niciodată din browser: backend-ul îl ia din token (/api/v2/me/...).
import type {
  Allergen,
  Currency,
  DailyMenu,
  DailyReport,
  FoodSavedSummary,
  Guid,
  Ingredient,
  IngredientName,
  KitchenFeedbackResponse,
  KitchenOfferClaim,
  LastMinuteOffer,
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

let auth: AuthBridge = { getToken: async () => null, onUnauthorized: () => {} };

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

  let res: Response;
  try {
    res = await fetch(BASE + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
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

export interface NewOrder {
  pickupWindow: PickupWindow;
  lines: { menuItemId: Guid; quantity: number }[];
  acknowledgeAllergens?: boolean;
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
    placeOrder: (order: NewOrder) => post<Order>(`/me/orders`, order),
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
    claimOffer: (offerId: Guid, acknowledgeAllergens = false) =>
      post<OfferClaim>(`/me/offers/${offerId}/claim`, { acknowledgeAllergens }),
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
