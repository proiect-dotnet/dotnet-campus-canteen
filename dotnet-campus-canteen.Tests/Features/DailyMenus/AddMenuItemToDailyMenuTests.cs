// Features/DailyMenus/AddMenuItemToDailyMenuTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.AddMenuItemToDailyMenu;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class AddMenuItemToDailyMenuTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingDailyMenuAndMenuItem_When_AddMenuItemToDailyMenu_Then_Returns200AndPersists()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var menuCreateResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date });
        var dailyMenu = await menuCreateResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        var itemCreateResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Soup", Price = 2.50m, Currency = Currency.EUR });
        var menuItem = await itemCreateResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { MenuItemId = menuItem!.Id };

        // Act
        var response = await Client.PostAsJsonAsync($"/api/v1/dailymenus/{dailyMenu!.Id}/menuitems", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<AddMenuItemToDailyMenuResponse>();
        body.Should().NotBeNull();
        body!.DailyMenuId.Should().Be(dailyMenu.Id);
        body.MenuItemId.Should().Be(menuItem.Id);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(dailyMenu.Id);
        saved.Should().NotBeNull();
        saved!.MenuItemIds.Should().Contain(menuItem.Id);
    }

    [Fact]
    public async Task Given_NonExistentDailyMenu_When_AddMenuItemToDailyMenu_Then_Returns404()
    {
        // Arrange
        var nonExistentMenuId = Guid.NewGuid();
        var itemCreateResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Soup", Price = 2.50m, Currency = Currency.EUR });
        var menuItem = await itemCreateResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { MenuItemId = menuItem!.Id };

        // Act
        var response = await Client.PostAsJsonAsync($"/api/v1/dailymenus/{nonExistentMenuId}/menuitems", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NonExistentMenuItem_When_AddMenuItemToDailyMenu_Then_Returns404()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var menuCreateResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date });
        var dailyMenu = await menuCreateResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        var nonExistentItemId = Guid.NewGuid();
        var request = new { MenuItemId = nonExistentItemId };

        // Act
        var response = await Client.PostAsJsonAsync($"/api/v1/dailymenus/{dailyMenu!.Id}/menuitems", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(dailyMenu.Id);
        saved.Should().NotBeNull();
        saved!.MenuItemIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DuplicateMenuItem_When_AddMenuItemToDailyMenu_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var menuCreateResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date });
        var dailyMenu = await menuCreateResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        var itemCreateResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Soup", Price = 2.50m, Currency = Currency.EUR });
        var menuItem = await itemCreateResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { MenuItemId = menuItem!.Id };
        // Add once successfully
        await Client.PostAsJsonAsync($"/api/v1/dailymenus/{dailyMenu!.Id}/menuitems", request);

        // Act — add again (duplicate)
        var response = await Client.PostAsJsonAsync($"/api/v1/dailymenus/{dailyMenu.Id}/menuitems", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(dailyMenu.Id);
        saved.Should().NotBeNull();
        saved!.MenuItemIds.Count.Should().Be(1);
    }
}
