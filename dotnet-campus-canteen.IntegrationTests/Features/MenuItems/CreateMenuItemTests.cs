// Features/MenuItems/CreateMenuItemTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class CreateMenuItemTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ValidRequest_When_CreateMenuItem_Then_Returns201AndPersistsItem()
    {
        // Arrange
        var request = new { Name = "Pasta Bolognese", Price = 4.50m, Currency = dotnet_campus_canteen.Domain.MenuItems.Currency.EUR };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().NotBeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(body.Id);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("Pasta Bolognese");
        saved.Price.Value.Should().Be(4.50m);
    }

    [Fact]
    public async Task Given_RequestWithoutCurrency_When_CreateMenuItem_Then_PersistsRon()
    {
        // Arrange: omit Currency entirely; RON is the canonical default.
        var request = new { Name = "Ciorbă de legume", Price = 12.00m };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        body.Should().NotBeNull();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(body!.Id);
        saved.Should().NotBeNull();
        saved!.Price.Currency.Should().Be(dotnet_campus_canteen.Domain.MenuItems.Currency.RON);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Given_BlankName_When_CreateMenuItem_Then_Returns400AndDatabaseUnchanged(
        string? name)
    {
        // Arrange
        var request = new { Name = name, Price = 4.50m, Currency = Currency.EUR };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NegativePrice_When_CreateMenuItem_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var request = new { Name = "Salad", Price = -1.00m, Currency = Currency.EUR };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_InvalidImgUrl_When_CreateMenuItem_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var request = new { Name = "Salad", Price = 3.00m, Currency = Currency.EUR, ImgUrl = "not-a-url" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ZeroPrice_When_CreateMenuItem_Then_Returns201()
    {
        // Arrange
        var request = new { Name = "Free Sample", Price = 0.00m, Currency = Currency.USD };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        body.Should().NotBeNull();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(body!.Id);
        saved.Should().NotBeNull();
        saved!.Price.Value.Should().Be(0.00m);
    }
}
