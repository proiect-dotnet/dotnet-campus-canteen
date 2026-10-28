// Features/DailyMenus/CreateDailyMenuTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class CreateDailyMenuTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ValidFutureDate_When_CreateDailyMenu_Then_Returns201AndPersistsMenu()
    {
        // Arrange
        var futureDate = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var request = new { Date = futureDate };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/dailymenus", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().NotBeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(body.Id);
        saved.Should().NotBeNull();
        saved!.MenuDate.Should().Be(futureDate);
    }

    [Fact]
    public async Task Given_TodayDate_When_CreateDailyMenu_Then_Returns201()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var request = new { Date = today };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/dailymenus", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();
        body.Should().NotBeNull();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(body!.Id);
        saved.Should().NotBeNull();
        saved!.MenuDate.Should().Be(today);
    }

    [Fact]
    public async Task Given_PastDate_When_CreateDailyMenu_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var pastDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-1));
        var request = new { Date = pastDate };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/dailymenus", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
    }
}
