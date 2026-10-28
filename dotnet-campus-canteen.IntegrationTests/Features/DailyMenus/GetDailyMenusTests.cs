// Features/DailyMenus/GetDailyMenusTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class GetDailyMenusTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_NoDailyMenus_When_GetDailyMenus_Then_Returns200WithEmptyList()
    {
        // Arrange
        // (no menus seeded)

        // Act
        var response = await Client.GetAsync("/api/v1/dailymenus");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetDailyMenusResponse>>();
        body.Should().NotBeNull();
        body.Should().BeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExistingDailyMenus_When_GetDailyMenus_Then_Returns200WithAllMenus()
    {
        // Arrange
        var date1 = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        var date2 = DateOnly.FromDateTime(DateTime.Today.AddDays(2));
        await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date1 });
        await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date2 });

        // Act
        var response = await Client.GetAsync("/api/v1/dailymenus");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetDailyMenusResponse>>();
        body.Should().NotBeNull();
        body!.Count.Should().Be(2);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Count().Should().Be(2);
    }
}
