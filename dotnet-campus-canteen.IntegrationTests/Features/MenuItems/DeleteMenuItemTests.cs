// Features/MenuItems/DeleteMenuItemTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class DeleteMenuItemTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingMenuItem_When_DeleteMenuItem_Then_Returns204AndRemovedFromDatabase()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "To Delete", Price = 2.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/menuitem/{created!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().BeNull();
    }

    [Fact]
    public async Task Given_NonExistentId_When_DeleteMenuItem_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/menuitem/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MenuItemReferencedInDailyMenu_When_DeleteMenuItem_Then_Returns204AndRemovesItemFromDailyMenu()
    {
        // Arrange
        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Pizza Margherita", Price = 6.00m, Currency = Currency.EUR });
        var createdItem = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var menuDate = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var menuResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = menuDate });
        var createdMenu = await menuResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        await Client.PostAsJsonAsync($"/api/v1/dailymenus/{createdMenu!.Id}/menuitems",
            new { MenuItemId = createdItem!.Id });

        // Act
        var response = await Client.DeleteAsync($"/api/v1/menuitem/{createdItem.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var savedItem = await db.MenuItems.FindAsync(createdItem.Id);
        savedItem.Should().BeNull();

        var savedMenu = await db.DailyMenus.FindAsync(createdMenu.Id);
        savedMenu.Should().NotBeNull();
        savedMenu!.MenuItemIds.Should().NotContain(createdItem.Id);
    }
}
