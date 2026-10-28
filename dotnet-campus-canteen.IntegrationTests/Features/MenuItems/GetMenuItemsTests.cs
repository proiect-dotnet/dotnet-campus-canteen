// Features/MenuItems/GetMenuItemsTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class GetMenuItemsTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_NoMenuItems_When_GetMenuItems_Then_Returns200WithEmptyList()
    {
        // Arrange
        // (no items seeded)

        // Act
        var response = await Client.GetAsync("/api/v1/menuitem");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetMenuItemsResponse>>();
        body.Should().NotBeNull();
        body.Should().BeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExistingMenuItems_When_GetMenuItems_Then_Returns200WithAllItems()
    {
        // Arrange
        await Client.PostAsJsonAsync("/api/v1/menuitem", new { Name = "Pizza", Price = 5.00m, Currency = Currency.EUR });
        await Client.PostAsJsonAsync("/api/v1/menuitem", new { Name = "Burger", Price = 6.00m, Currency = Currency.EUR });

        // Act
        var response = await Client.GetAsync("/api/v1/menuitem");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetMenuItemsResponse>>();
        body.Should().NotBeNull();
        body!.Count.Should().Be(2);
        body.Select(i => i.Name).Should().Contain("Pizza").And.Contain("Burger");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Count().Should().Be(2);
    }

    [Fact]
    public async Task Given_ExistingMenuItems_When_GetMenuItemsWithOnlyAvailableTrue_Then_Returns200WithAvailableItems()
    {
        // Arrange
        var request = new
        {
            Name = "French Fries",
            Price = 3.50m,
            Currency = Currency.EUR,
            Ingredients = new[] { Ingredient.Potato }
        };
        await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Act
        var response = await Client.GetAsync("/api/v1/menuitem?onlyAvailable=true");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetMenuItemsResponse>>();
        body.Should().NotBeNull();
        body!.Should().ContainSingle(i => i.Name == "French Fries");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Count().Should().Be(1);
    }
}
