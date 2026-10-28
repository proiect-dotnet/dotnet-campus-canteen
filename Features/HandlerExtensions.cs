using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

namespace dotnet_campus_canteen.Features;

public static class HandlerExtensions
{
  public static IServiceCollection AddFeatureHandlers(this IServiceCollection services)
  {
    // MenuItems
    services.AddScoped<ICommandHandler<CreateMenuItemCommand, CreateMenuItemResponse>, CreateMenuItemHandler>();
    services.AddScoped<IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse>, GetMenuItemByIdHandler>();

    return services;
  }
}
