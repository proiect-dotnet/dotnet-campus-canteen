using dotnet_campus_canteen.Features.Admin.Settings;
using dotnet_campus_canteen.Features.Admin.Settings.GetSettings;
using dotnet_campus_canteen.Features.Admin.Settings.UpdateSettings;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.DeleteDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;
using dotnet_campus_canteen.Features.DailyMenus.GetPickupWindows;
using dotnet_campus_canteen.Features.DailyMenus.AddMenuItemToDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.RemoveMenuItemFromDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;
using dotnet_campus_canteen.Features.ExchangeRates.GetExchangeRate;
using dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;
using dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;
using dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;
using dotnet_campus_canteen.Features.Kitchen.GetKitchenFeedback;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.DeleteMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemImgUrl;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemName;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;
using dotnet_campus_canteen.Features.Orders.CancelOrder;
using dotnet_campus_canteen.Features.Orders.ConfirmOrder;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrderById;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using dotnet_campus_canteen.Features.Orders.GetOrderStatus;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Orders.DeleteOrder;
using dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;
using dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;
using dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;
using dotnet_campus_canteen.Features.Orders.MarkOrderReady;
using dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;
using dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;
using dotnet_campus_canteen.Features.Orders.UpdateOrder;
using dotnet_campus_canteen.Features.Payments.ConfirmPayment;
using dotnet_campus_canteen.Features.Payments.FailPayment;
using dotnet_campus_canteen.Features.Payments.StripeWebhook;
using dotnet_campus_canteen.Features.Reports.GetDailyReport;
using dotnet_campus_canteen.Features.Stocks.GetStocks;
using dotnet_campus_canteen.Features.Stocks.UpdateStockCount;
using dotnet_campus_canteen.Features.Students.AddOrderToStudent;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.DeleteStudent;
using dotnet_campus_canteen.Features.Students.GetStudentById;
using dotnet_campus_canteen.Features.Students.GetStudentByPhoneNumber;
using dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;
using dotnet_campus_canteen.Features.Students.GetStudents;
using dotnet_campus_canteen.Features.Students.GetStudentsByLastName;
using dotnet_campus_canteen.Features.Students.RemoveOrderFromStudent;
using dotnet_campus_canteen.Features.Students.UpdateStudent;
using dotnet_campus_canteen.Features.Students.UpdateStudentAllergies;
using dotnet_campus_canteen.Features.Students.UpdateStudentFirstName;
using dotnet_campus_canteen.Features.Students.UpdateStudentLastName;
using dotnet_campus_canteen.Features.Students.UpdateStudentPhoneNumber;
using dotnet_campus_canteen.Features.Common.Validation;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace dotnet_campus_canteen.Features;

public static class HandlerExtensions
{
  public static IServiceCollection AddFeatureHandlers(this IServiceCollection services)
  {
    services.TryAddSingleton(TimeProvider.System);

    // The canteen's wall clock (local time zone), used by every business rule
    // that depends on "now"/"today" as the institution sees it. See ICanteenClock.
    // Scoped (not singleton) so it resolves the ambient TimeProvider per request:
    // integration tests swap TimeProvider per web-host, and a captured singleton
    // would keep the original clock and ignore the swap.
    services.TryAddScoped<dotnet_campus_canteen.Domain.Common.ICanteenClock,
      dotnet_campus_canteen.Infrastructure.Time.CanteenClock>();

    // MenuItems
    services.AddScoped<ICommandHandler<CreateMenuItemCommand, CreateMenuItemResponse>, CreateMenuItemHandler>();
    services.AddScoped<IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse>, GetMenuItemByIdHandler>();
    services.AddScoped<IQueryHandler<GetMenuItemsQuery, IReadOnlyList<GetMenuItemsResponse>>, GetMenuItemsHandler>();
    services.AddScoped<ICommandHandler<UpdateMenuItemCommand, UpdateMenuItemResponse>, UpdateMenuItemHandler>();
    services.AddScoped<ICommandHandler<DeleteMenuItemCommand>, DeleteMenuItemHandler>();
    services.AddScoped<ICommandHandler<UpdateMenuItemPriceCommand, UpdateMenuItemPriceResponse>, UpdateMenuItemPriceHandler>();
    services.AddScoped<ICommandHandler<UpdateMenuItemNameCommand, UpdateMenuItemNameResponse>, UpdateMenuItemNameHandler>();
    services.AddScoped<ICommandHandler<UpdateMenuItemImgUrlCommand, UpdateMenuItemImgUrlResponse>, UpdateMenuItemImgUrlHandler>();

    // DailyMenus
    services.AddScoped<ICommandHandler<CreateDailyMenuCommand, CreateDailyMenuResponse>, CreateDailyMenuHandler>();
    services.AddScoped<IQueryHandler<GetDailyMenuByIdQuery, GetDailyMenuByIdResponse>, GetDailyMenuByIdHandler>();
    services.AddScoped<IQueryHandler<GetDailyMenusQuery, IReadOnlyList<GetDailyMenusResponse>>, GetDailyMenusHandler>();
    services.AddScoped<ICommandHandler<UpdateDailyMenuCommand, UpdateDailyMenuResponse>, UpdateDailyMenuHandler>();
    services.AddScoped<ICommandHandler<DeleteDailyMenuCommand>, DeleteDailyMenuHandler>();
    services.AddScoped<ICommandHandler<AddMenuItemToDailyMenuCommand, AddMenuItemToDailyMenuResponse>, AddMenuItemToDailyMenuHandler>();
    services.AddScoped<ICommandHandler<RemoveMenuItemFromDailyMenuCommand>, RemoveMenuItemFromDailyMenuHandler>();
    services.AddScoped<IQueryHandler<GetDailyMenuByDateQuery, GetDailyMenuByDateResponse>, GetDailyMenuByDateHandler>();
    services.AddScoped<IQueryHandler<GetDailyMenuSuggestionQuery, GetDailyMenuSuggestionResponse>, GetDailyMenuSuggestionHandler>();
    services.AddScoped<IQueryHandler<GetPickupWindowsQuery, IReadOnlyList<PickupWindowCapacityDto>>, GetPickupWindowsHandler>();

    // Orders
    services.AddScoped<ICommandHandler<CreateOrderCommand, CreateOrderResponse>, CreateOrderHandler>();
    services.AddScoped<ICommandHandler<UpdateOrderCommand, UpdateOrderResponse>, UpdateOrderHandler>();
    services.AddScoped<ICommandHandler<CancelOrderCommand, CancelOrderResponse>, CancelOrderHandler>();
    services.AddScoped<ICommandHandler<RemoveIngredientFromOrderCommand, RemoveIngredientFromOrderResponse>, RemoveIngredientFromOrderHandler>();
    services.AddScoped<ICommandHandler<ConfirmOrderCommand, ConfirmOrderResponse>, ConfirmOrderHandler>();
    services.AddScoped<ICommandHandler<MarkOrderReadyCommand, MarkOrderReadyResponse>, MarkOrderReadyHandler>();
    services.AddScoped<ICommandHandler<MarkOrderPickedUpCommand, MarkOrderPickedUpResponse>, MarkOrderPickedUpHandler>();
    services.AddScoped<ICommandHandler<MarkOrderNoShowCommand, MarkOrderNoShowResponse>, MarkOrderNoShowHandler>();
    services.AddScoped<ICommandHandler<MarkAlmostReadyOrdersCommand, MarkAlmostReadyOrdersResponse>, MarkAlmostReadyOrdersHandler>();
    services.AddScoped<ICommandHandler<ProcessExpiredOrdersCommand, ProcessExpiredOrdersResponse>, ProcessExpiredOrdersHandler>();
    services.AddScoped<IQueryHandler<GetOrderReadyTimeQuery, GetOrderReadyTimeResponse>, GetOrderReadyTimeHandler>();
    services.AddScoped<IQueryHandler<GetOrderByIdQuery, GetOrderByIdResponse>, GetOrderByIdHandler>();
    services.AddScoped<IQueryHandler<GetOrderStatusQuery, GetOrderStatusResponse>, GetOrderStatusHandler>();
    services.AddScoped<ICommandHandler<DeleteOrderCommand>, DeleteOrderHandler>();
    services.AddScoped<IQueryHandler<GetOrdersQuery, IReadOnlyList<GetOrdersResponse>>, GetOrdersHandler>();

    // Reports
    services.AddScoped<IQueryHandler<GetDailyReportQuery, GetDailyReportResponse>, GetDailyReportHandler>();

    // Exchange rate (display-only RON <-> EUR rate for the UI)
    services.AddScoped<IQueryHandler<GetExchangeRateQuery, GetExchangeRateResponse>, GetExchangeRateHandler>();

    // Payments
    services.AddScoped<ICommandHandler<ConfirmPaymentCommand, ConfirmPaymentResponse>, ConfirmPaymentHandler>();
    services.AddScoped<ICommandHandler<FailPaymentCommand, FailPaymentResponse>, FailPaymentHandler>();
    // Thin adapter over the two payment commands for the signature-verified Stripe webhook.
    services.AddScoped<StripeWebhookProcessor>();
    // Stocks
    services.AddScoped<ICommandHandler<UpdateStockCountCommand, UpdateStockCountResponse>, UpdateStockCountHandler>();
    services.AddScoped<IQueryHandler<GetStocksQuery, IReadOnlyList<StockDto>>, GetStocksHandler>();

    // Students
    services.AddScoped<ICommandHandler<CreateStudentCommand, CreateStudentResponse>, CreateStudentHandler>();
    services.AddScoped<ICommandHandler<AddOrderToStudentCommand, AddOrderToStudentResponse>, AddOrderToStudentHandler>();
    services.AddScoped<ICommandHandler<DeleteStudentCommand>, DeleteStudentHandler>();
    services.AddScoped<IQueryHandler<GetStudentByIdQuery, GetStudentByIdResponse>, GetStudentByIdHandler>();
    services.AddScoped<IQueryHandler<GetStudentPenaltyStatusQuery, GetStudentPenaltyStatusResponse>, GetStudentPenaltyStatusHandler>();
    services.AddScoped<IQueryHandler<GetStudentByPhoneNumberQuery, GetStudentByPhoneNumberResponse>, GetStudentByPhoneNumberHandler>();
    services.AddScoped<IQueryHandler<GetStudentsQuery, IReadOnlyList<GetStudentsResponse>>, GetStudentsHandler>();
    services.AddScoped<IQueryHandler<GetStudentsByLastNameQuery, IReadOnlyList<GetStudentsByLastNameResponse>>, GetStudentsByLastNameHandler>();
    services.AddScoped<ICommandHandler<RemoveOrderFromStudentCommand>, RemoveOrderFromStudentHandler>();
    services.AddScoped<ICommandHandler<UpdateStudentCommand, UpdateStudentResponse>, UpdateStudentHandler>();
    services.AddScoped<ICommandHandler<UpdateStudentFirstNameCommand, UpdateStudentFirstNameResponse>, UpdateStudentFirstNameHandler>();
    services.AddScoped<ICommandHandler<UpdateStudentLastNameCommand, UpdateStudentLastNameResponse>, UpdateStudentLastNameHandler>();
    services.AddScoped<ICommandHandler<UpdateStudentPhoneNumberCommand, UpdateStudentPhoneNumberResponse>, UpdateStudentPhoneNumberHandler>();
    services.AddScoped<ICommandHandler<UpdateStudentAllergiesCommand, UpdateStudentAllergiesResponse>, UpdateStudentAllergiesHandler>();

    // Forecasting
    services.AddScoped<IQueryHandler<GetOrderForecastQuery, IReadOnlyList<GetOrderForecastResponse>>, GetOrderForecastHandler>();
    services.AddScoped<IQueryHandler<GetMenuItemForecastQuery, IReadOnlyList<GetMenuItemForecastResponse>>, GetMenuItemForecastHandler>();
    services.AddScoped<IQueryHandler<GetStockNeedsQuery, GetStockNeedsResponse>, GetStockNeedsHandler>();

    // Kitchen
    services.AddScoped<IQueryHandler<GetKitchenFeedbackQuery, GetKitchenFeedbackResponse>, GetKitchenFeedbackHandler>();

    // Admin settings (runtime-editable operational configuration)
    services.AddScoped<IQueryHandler<GetSettingsQuery, SettingsResponse>, GetSettingsHandler>();
    services.AddScoped<ICommandHandler<UpdateSettingsCommand, SettingsResponse>, UpdateSettingsHandler>();

    // Loyalty rewards (earn/redeem/refund). The service is the single choke point used by the
    // order-creation and pickup/cancel/noshow handlers; it writes within their ambient UoW.
    services.AddScoped<dotnet_campus_canteen.Features.Loyalty.LoyaltyService>();

    services.AddAccountFeatures();
    services.AddOfferFeatures();
    services.AddPickupRecommendationFeatures();
    services.AddFeedbackFeatures();
    services.AddStockAlertFeatures();

    // Input validation (FluentValidation). Registers the validators; the per-command
    // decorator wrappers (ValidateCommand<...>) are added below, AFTER the handlers they wrap.
    services.AddInputValidators();
    services.AddValidatedCommands();

    return services;
  }
}
