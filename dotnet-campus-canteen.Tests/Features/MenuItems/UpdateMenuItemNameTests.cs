// Features/MenuItems/UpdateMenuItemNameTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemName;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class UpdateMenuItemNameTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingMenuItem_When_UpdateMenuItemName_Then_Returns200AndPersistsName()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Old Pizza", Price = 7.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { Name = "New Pizza" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{created!.Id}/name", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateMenuItemNameResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.Name.Should().Be("New Pizza");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("New Pizza");
    }

    [Fact]
    public async Task Given_NonExistentMenuItem_When_UpdateMenuItemName_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new { Name = "Some Name" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{nonExistentId}/name", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Given_BlankName_When_UpdateMenuItemName_Then_Returns400AndDatabaseUnchanged(
        string? name)
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Initial Pizza", Price = 7.00m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { Name = name };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{created!.Id}/name", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("Initial Pizza");
    }
}
