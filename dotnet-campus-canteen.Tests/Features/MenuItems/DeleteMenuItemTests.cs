// Features/MenuItems/DeleteMenuItemTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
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
}
