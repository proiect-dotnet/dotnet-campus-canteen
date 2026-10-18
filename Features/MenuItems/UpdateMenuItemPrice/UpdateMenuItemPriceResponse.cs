using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;

public record class UpdateMenuItemPriceResponse(Guid Id, decimal Price, Currency Currency);
