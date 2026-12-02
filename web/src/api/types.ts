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
} as const;
export type OrderStatus = (typeof OrderStatus)[keyof typeof OrderStatus];

/** Domain/MenuItems/Currency.cs: 0 USD, 1 EUR, 2 RON */
export type Currency = 0 | 1 | 2;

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
  student: { id: Guid; firstName: string; lastName: string; phoneNumber: string; allergies: Allergen[] } | null;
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

export interface Order {
  id: Guid;
  studentId: Guid;
  pickupWindow: PickupWindow;
  status: OrderStatus;
  lines: OrderLine[];
  total: { value: number; currency: Currency };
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
