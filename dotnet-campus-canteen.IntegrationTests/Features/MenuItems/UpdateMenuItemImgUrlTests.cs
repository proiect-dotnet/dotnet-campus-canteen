// Features/MenuItems/UpdateMenuItemImgUrlTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemImgUrl;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class UpdateMenuItemImgUrlTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingMenuItem_When_UpdateMenuItemImgUrl_Then_Returns200AndPersistsUrl()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Salad", Price = 3.50m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { ImgUrl = "https://example.com/salad.jpg" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{created!.Id}/imgurl", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateMenuItemImgUrlResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.ImgUrl.Should().Be("https://example.com/salad.jpg");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.ImgUrl.Should().Be("https://example.com/salad.jpg");
    }

    [Fact]
    public async Task Given_NonExistentMenuItem_When_UpdateMenuItemImgUrl_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new { ImgUrl = "https://example.com/salad.jpg" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{nonExistentId}/imgurl", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_InvalidUrl_When_UpdateMenuItemImgUrl_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Salad", Price = 3.50m, Currency = Currency.EUR });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var request = new { ImgUrl = "not-a-valid-url" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/menuitem/{created!.Id}/imgurl", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.ImgUrl.Should().BeEmpty();
    }
}
