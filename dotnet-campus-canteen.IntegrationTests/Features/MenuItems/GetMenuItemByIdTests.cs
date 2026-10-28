// Features/MenuItems/GetMenuItemByIdTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class GetMenuItemByIdTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingMenuItem_When_GetMenuItemById_Then_Returns200WithItem()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Spaghetti", Price = 5.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        // Act
        var response = await Client.GetAsync($"/api/v1/menuitem/{created!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMenuItemByIdResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.Name.Should().Be("Spaghetti");
        body.Price.Should().Be(5.00m);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_NonExistentId_When_GetMenuItemById_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.GetAsync($"/api/v1/menuitem/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }
}
