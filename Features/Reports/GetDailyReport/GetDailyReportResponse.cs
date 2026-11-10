using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.Reports.GetDailyReport;

public record GetDailyReportResponse(
    DateOnly Date,
    int TotalOrders,
    decimal TotalRevenue,
    Currency Currency,
    int PlacedOrdersCount,
    int CookingOrdersCount,
    int AlmostReadyOrdersCount,
    int ReadyOrdersCount,
    int PickedUpOrdersCount,
    int CancelledOrdersCount,
    int NoShowOrdersCount,
    IReadOnlyList<MenuItemSalesDto> ItemsSold);
