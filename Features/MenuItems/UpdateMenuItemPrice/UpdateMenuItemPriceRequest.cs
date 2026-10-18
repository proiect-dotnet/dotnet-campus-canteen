using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;

public record class UpdateMenuItemPriceRequest(decimal Price, Currency Currency);
