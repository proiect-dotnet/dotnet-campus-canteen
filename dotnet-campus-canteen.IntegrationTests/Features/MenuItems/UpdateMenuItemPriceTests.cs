// Features/MenuItems/UpdateMenuItemPriceTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class UpdateMenuItemPriceTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingMenuItem_When_UpdateMenuItemPrice_Then_Returns200AndPersistsPrice()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Sandwich", Price = 4.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { Price = 6.50m, Currency = Currency.EUR };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{created!.Id}/price", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateMenuItemPriceResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.Price.Should().Be(6.50m);
        body.Currency.Should().Be(Currency.EUR);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.Price.Value.Should().Be(6.50m);
    }

    [Fact]
    public async Task Given_NonExistentMenuItem_When_UpdateMenuItemPrice_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new { Price = 5.00m, Currency = Currency.EUR };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{nonExistentId}/price", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NegativePrice_When_UpdateMenuItemPrice_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Sandwich", Price = 4.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { Price = -2.00m, Currency = Currency.EUR };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{created!.Id}/price", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.Price.Value.Should().Be(4.00m);
    }
}
