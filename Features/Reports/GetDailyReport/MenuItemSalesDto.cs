namespace dotnet_campus_canteen.Features.Reports.GetDailyReport;

public record MenuItemSalesDto(Guid MenuItemId, string Name, int PortionsSold, decimal Revenue);
