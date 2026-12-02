// Singurul loc din interfață care vorbește cu API-ul .NET.
// Toate rutele sunt sub /api/v1 (proxy-ul Vite le trimite la http://localhost:5119).
import type {
  Allergen,
  CreateOrderRequest,
  DailyMenu,
  DailyReport,
  Guid,
  IngredientName,
  MenuItem,
  MenuSuggestion,
  Order,
  OrderForecastDay,
  PenaltyStatus,
  ProcessExpiredResponse,
  ReadyTime,
  StatusChange,
  Stock,
  StockNeeds,
  Student,
} from "./types";

const BASE = "/api/v1";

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

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  let res: Response;
  try {
    res = await fetch(BASE + path, {
      method,
      headers: body === undefined ? undefined : { "Content-Type": "application/json" },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new ApiError(0, "Network error");
  }

  if (res.status === 204) return undefined as T;

  const text = await res.text();
  // Când API-ul .NET e oprit, proxy-ul Vite răspunde cu 5xx și corp gol.
  if (res.status >= 500 && text.trim() === "") {
    throw new ApiError(0, "API unreachable");
  }
  if (!res.ok) {
    // Backend-ul întoarce erorile ca un string JSON simplu: "Order with ID ... was not found".
    // Pentru JSON invalid poate întoarce un stack trace, de aceea păstrăm doar primul rând.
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
const del = <T>(path: string) => request<T>("DELETE", path);

export const api = {
  student: {
    byPhone: (phone: string) => get<Student>(`/student/phonenumber/${encodeURIComponent(phone)}`),
    byId: (id: Guid) => get<Student>(`/student/${id}`),
    create: (firstName: string, lastName: string, phoneNumber: string, allergies: Allergen[] = []) =>
      post<{ id: Guid }>(`/student`, { firstName, lastName, phoneNumber, allergies }),
    // Atenție: ruta e /students (plural), separată de grupul /student.
    penaltyStatus: (id: Guid) => get<PenaltyStatus>(`/students/${id}/penalty-status`),
    menuItems: () => get<MenuItem[]>(`/student/menuitem`),
    dailyMenuByDate: (date: string) => get<DailyMenu>(`/student/dailymenus/date/${date}`),
    placeOrder: (req: CreateOrderRequest) => post<Order>(`/student/orders`, req),
    orders: (studentId: Guid) => get<Order[]>(`/student/orders?studentId=${studentId}`),
    order: (id: Guid) => get<Order>(`/student/orders/${id}`),
    readyTime: (id: Guid) => get<ReadyTime>(`/student/orders/${id}/ready-time`),
    cancel: (id: Guid) => post<Order>(`/student/orders/${id}/cancel`),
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
    removeFromMenu: (menuId: Guid, menuItemId: Guid) =>
      del<void>(`/kitchen/dailymenus/${menuId}/menuitems/${menuItemId}`),
  },
  admin: {
    dailyReport: (date: string) => get<DailyReport>(`/reports/daily?date=${date}`),
    stocks: () => get<Stock[]>(`/stocks`),
    setStock: (ingredient: IngredientName, quantity: number) =>
      put<{ ingredient: number; quantity: number }>(`/stocks/${ingredient}`, { quantity }),
    orderForecast: (days: number) => get<OrderForecastDay[]>(`/forecast/orders?days=${days}`),
    stockNeeds: (days: number) => get<StockNeeds>(`/forecast/stock-needs?days=${days}`),
  },
};
