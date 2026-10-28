// Features/DailyMenus/UpdateDailyMenuTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class UpdateDailyMenuTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingDailyMenu_When_UpdateDailyMenu_Then_Returns200AndPersistsUpdate()
    {
        // Arrange
        var originalDate = DateOnly.FromDateTime(DateTime.Today.AddDays(5));
        var createResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = originalDate });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        var newDate = DateOnly.FromDateTime(DateTime.Today.AddDays(10));
        var updateRequest = new { MenuDate = newDate };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/dailymenus/{created!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateDailyMenuResponse>();
        body.Should().NotBeNull();
        body!.MenuDate.Should().Be(newDate);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.MenuDate.Should().Be(newDate);
    }

    [Fact]
    public async Task Given_NonExistentId_When_UpdateDailyMenu_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var newDate = DateOnly.FromDateTime(DateTime.Today.AddDays(10));
        var updateRequest = new { MenuDate = newDate };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/dailymenus/{nonExistentId}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_PastDate_When_UpdateDailyMenu_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var originalDate = DateOnly.FromDateTime(DateTime.Today.AddDays(5));
        var createResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = originalDate });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        var pastDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-1));
        var updateRequest = new { MenuDate = pastDate };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/dailymenus/{created!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.MenuDate.Should().Be(originalDate);
    }
}
