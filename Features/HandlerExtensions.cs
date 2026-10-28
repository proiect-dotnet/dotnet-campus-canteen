using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.DeleteMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;

namespace dotnet_campus_canteen.Features;

public static class HandlerExtensions
{
  public static IServiceCollection AddFeatureHandlers(this IServiceCollection services)
  {
    // MenuItems
    services.AddScoped<ICommandHandler<CreateMenuItemCommand, CreateMenuItemResponse>, CreateMenuItemHandler>();
    services.AddScoped<IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse>, GetMenuItemByIdHandler>();
    services.AddScoped<IQueryHandler<GetMenuItemsQuery, IReadOnlyList<GetMenuItemsResponse>>, GetMenuItemsHandler>();
    services.AddScoped<ICommandHandler<UpdateMenuItemCommand, UpdateMenuItemResponse>, UpdateMenuItemHandler>();
    services.AddScoped<ICommandHandler<DeleteMenuItemCommand>, DeleteMenuItemHandler>();
    services.AddScoped<ICommandHandler<UpdateMenuItemPriceCommand, UpdateMenuItemPriceResponse>, UpdateMenuItemPriceHandler>();

    return services;
  }
}
