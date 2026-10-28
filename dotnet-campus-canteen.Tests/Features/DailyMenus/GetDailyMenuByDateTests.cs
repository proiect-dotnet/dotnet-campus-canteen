// Features/DailyMenus/GetDailyMenuByDateTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class GetDailyMenuByDateTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingMenuForDate_When_GetDailyMenuByDate_Then_Returns200WithMenu()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(3));
        var createResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        // Act
        var response = await Client.GetAsync($"/api/v1/dailymenus/date/{date:yyyy-MM-dd}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetDailyMenuByDateResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created!.Id);
        body.MenuDate.Should().Be(date);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(created.Id);
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_NoMenuForDate_When_GetDailyMenuByDate_Then_Returns404()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(5));

        // Act
        var response = await Client.GetAsync($"/api/v1/dailymenus/date/{date:yyyy-MM-dd}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
    }
}
