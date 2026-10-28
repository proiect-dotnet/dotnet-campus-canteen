// Features/DailyMenus/GetDailyMenuByIdTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class GetDailyMenuByIdTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingDailyMenu_When_GetDailyMenuById_Then_Returns200WithMenu()
    {
        // Arrange
        var futureDate = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var createResponse = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = futureDate });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();

        // Act
        var response = await Client.GetAsync($"/api/v1/dailymenus/{created!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetDailyMenuByIdResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.MenuDate.Should().Be(futureDate);
        body.MenuItemIds.Should().BeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.DailyMenus.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.MenuDate.Should().Be(futureDate);
    }

    [Fact]
    public async Task Given_NonExistentId_When_GetDailyMenuById_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.GetAsync($"/api/v1/dailymenus/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
    }
}
