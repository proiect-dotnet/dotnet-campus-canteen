// Features/DailyMenus/DeleteDailyMenuTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class DeleteDailyMenuTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingDailyMenu_When_DeleteDailyMenu_Then_Returns204AndRemovedFromDatabase()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var createResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/dailymenus/{created!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(created.Id);
        saved.Should().BeNull();
    }

    [Fact]
    public async Task Given_NonExistentId_When_DeleteDailyMenu_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/dailymenus/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
    }
}
