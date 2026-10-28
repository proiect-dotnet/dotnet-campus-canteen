// Features/DailyMenus/RemoveMenuItemFromDailyMenuTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class RemoveMenuItemFromDailyMenuTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_MenuItemInDailyMenu_When_RemoveMenuItemFromDailyMenu_Then_Returns204AndRemovedFromDatabase()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var menuCreateResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date });
        var dailyMenu = await menuCreateResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        var itemCreateResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Salad", Price = 3.00m, Currency = Currency.EUR });
        var menuItem = await itemCreateResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        // Add the item first
        await Client.PostAsJsonAsync($"/api/v1/dailymenus/{dailyMenu!.Id}/menuitems",
            new { MenuItemId = menuItem!.Id });

        // Act
        var response = await Client.DeleteAsync($"/api/v1/dailymenus/{dailyMenu.Id}/menuitems/{menuItem.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(dailyMenu.Id);
        saved.Should().NotBeNull();
        saved!.MenuItemIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NonExistentDailyMenu_When_RemoveMenuItemFromDailyMenu_Then_Returns404()
    {
        // Arrange
        var nonExistentMenuId = Guid.NewGuid();
        var nonExistentItemId = Guid.NewGuid();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/dailymenus/{nonExistentMenuId}/menuitems/{nonExistentItemId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MenuItemNotInDailyMenu_When_RemoveMenuItemFromDailyMenu_Then_Returns404AndDatabaseUnchanged()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var menuCreateResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date });
        var dailyMenu = await menuCreateResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        var nonExistentItemId = Guid.NewGuid();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/dailymenus/{dailyMenu!.Id}/menuitems/{nonExistentItemId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(dailyMenu.Id);
        saved.Should().NotBeNull();
        saved!.MenuItemIds.Should().BeEmpty();
    }
}
