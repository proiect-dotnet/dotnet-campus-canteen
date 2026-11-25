using dotnet_campus_canteen.Domain.MenuSuggestions;

namespace dotnet_campus_canteen.Infrastructure.MenuSuggestions;

public static class MenuSuggestionExtensions
{
  // Needs the services of AddForecasting() and AddReadyTimeEstimation().
  public static IServiceCollection AddDailyMenuSuggestions(this IServiceCollection services)
  {
    services.AddSingleton<IDailyMenuSuggester, ForecastDailyMenuSuggester>();

    return services;
  }
}
