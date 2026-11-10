using dotnet_campus_canteen.Features.Reports.GetDailyReport;

namespace dotnet_campus_canteen.Features.Reports;

public static class ReportsEndpoints
{
  public static void MapReportsEndpoints(this IEndpointRouteBuilder app)
  {
    var reportsGroup = app.MapGroup("/api/v1/reports");
    GetDailyReportEndpoint.Map(reportsGroup);

    var adminStatsGroup = app.MapGroup("/api/v1/admin/statistics");
    GetDailyReportEndpoint.Map(adminStatsGroup);
  }
}
