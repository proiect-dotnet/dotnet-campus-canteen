// Features/MenuItems/UpdateMenuItemTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class UpdateMenuItemTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingMenuItem_When_UpdateMenuItem_Then_Returns200AndPersistsUpdate()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Old Name", Price = 3.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var updateRequest = new { Name = "New Name", Price = 7.50m, Currency = Currency.EUR };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/menuitem/{created!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateMenuItemResponse>();
        body.Should().NotBeNull();
        body!.Name.Should().Be("New Name");
        body.Price.Should().Be(7.50m);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("New Name");
        saved.Price.Value.Should().Be(7.50m);
    }

    [Fact]
    public async Task Given_NonExistentId_When_UpdateMenuItem_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var updateRequest = new { Name = "Something", Price = 5.00m, Currency = Currency.EUR };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/menuitem/{nonExistentId}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_BlankName_When_UpdateMenuItem_Then_Returns400AndDatabaseUnchanged(
        string blankName)
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Original", Price = 3.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var updateRequest = new { Name = blankName, Price = 5.00m, Currency = Currency.EUR };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/menuitem/{created!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("Original");
    }

    [Fact]
    public async Task Given_NegativePrice_When_UpdateMenuItem_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Item", Price = 3.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var updateRequest = new { Name = "Item", Price = -5.00m, Currency = Currency.EUR };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/menuitem/{created!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.Price.Value.Should().Be(3.00m);
    }
}
