using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.PickupRecommendations.GetPickupRecommendation;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Features.Me;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.PickupRecommendations;

/// <summary>GET /api/v2/menus/{date}/pickup-windows/recommendation</summary>
public class GetPickupRecommendationTests : MeTestBase
{
    private static readonly DateOnly Tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));

    private static string Url(DateOnly date, params Guid[] menuItemIds) =>
        $"/api/v2/menus/{date:yyyy-MM-dd}/pickup-windows/recommendation"
        + (menuItemIds.Length == 0 ? "" : "?" + string.Join("&", menuItemIds.Select(id => $"menuItemIds={id}")));

    private async Task BookAsync(HttpClient student, Guid menuItemId, TimeOnly slot, int count)
    {
        var start = Tomorrow.ToDateTime(slot);
        for (var i = 0; i < count; i++)
        {
            var res = await student.PostAsJsonAsync("/api/v2/me/orders", new
            {
                PickupWindow = new { Start = start, End = start.AddMinutes(15) },
                Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
            });
            res.StatusCode.Should().Be(HttpStatusCode.Created);
        }
    }

    [Fact]
    public async Task Given_NoToken_When_GetRecommendation_Then_Returns401()
    {
        // Act
        var response = await Client.GetAsync(Url(Tomorrow));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_BookedWindows_When_StudentGetsRecommendation_Then_Returns200WithLoadsAndQuietestWindow()
    {
        // Arrange: 11:00 has 2 orders, 11:15 has 1, the rest are empty.
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana-recommend");
        await CreateProfileAsync(ana, "0744400001");
        await BookAsync(ana, itemId, new TimeOnly(11, 0), 2);
        await BookAsync(ana, itemId, new TimeOnly(11, 15), 1);
        var ordersBefore = await CountOrdersAsync();

        // Act
        var response = await ana.GetAsync(Url(Tomorrow, itemId, itemId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetPickupRecommendationResponse>();
        body!.Date.Should().Be(Tomorrow);
        body.Windows.Should().HaveCount(16);
        body.Windows[0].BookedCount.Should().Be(2);
        body.Windows[0].LoadPercent.Should().Be(10);
        body.Windows[1].BookedCount.Should().Be(1);
        body.Recommended!.WindowStart.Should().Be(Tomorrow.ToDateTime(new TimeOnly(11, 30)));
        body.Windows.Should().ContainSingle(w => w.IsRecommended).Which.WindowStart.Should().Be(body.Recommended.WindowStart);
        body.Reason.Should().Be("Cel mai liniștit: 11:30, nicio comandă programată");
        body.EstimatedPreparationMinutes.Should().BePositive();
        (await CountOrdersAsync()).Should().Be(ordersBefore);
    }

    [Fact]
    public async Task Given_FullWindow_When_GetRecommendation_Then_WindowMarkedFullAndNotRecommended()
    {
        // Arrange: capacity 15 (the minimum configurable), 11:00 filled up.
        using var customFactory = Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.Configure<PickupWindowOptions>(o => o.MaxOrdersPerWindow = 15)));
        var student = customFactory.CreateClient();
        student.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, KeycloakRealmRoles.Student);
        student.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "ana-full");
        (await student.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "0744400002" })).EnsureSuccessStatusCode();
        var itemId = await CreateOrderableMenuItemAsync();
        await BookAsync(student, itemId, new TimeOnly(11, 0), 15);

        // Act
        var response = await student.GetAsync(Url(Tomorrow));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetPickupRecommendationResponse>();
        body!.Windows[0].IsFull.Should().BeTrue();
        body.Windows[0].LoadPercent.Should().Be(100);
        body.Windows[0].IsAvailable.Should().BeFalse();
        body.Windows[0].UnavailableReason.Should().Be("Full");
        body.Recommended!.WindowStart.Should().Be(Tomorrow.ToDateTime(new TimeOnly(11, 15)));
        (await CountOrdersAsync()).Should().Be(15);
    }

    [Fact]
    public async Task Given_ClockLateInTheDay_When_GetRecommendationForToday_Then_PastAndNotReadyWindowsAreSkipped()
    {
        // Arrange: it is 14:28 local time; any estimate is at least a few minutes, so 14:30 is too early.
        using var lateFactory = Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.AddSingleton<TimeProvider>(new FixedTimeProvider(new TimeSpan(14, 28, 0)))));
        var student = lateFactory.CreateClient();
        student.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, KeycloakRealmRoles.Student);
        var today = DateOnly.FromDateTime(lateFactory.Services.GetRequiredService<TimeProvider>().GetLocalNow().DateTime);

        // Act
        var response = await student.GetAsync(Url(today));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetPickupRecommendationResponse>();
        body!.Windows.Where(w => w.WindowStart <= today.ToDateTime(new TimeOnly(14, 15))).Should().OnlyContain(w => w.UnavailableReason == "Past");
        body.Windows.Single(w => w.WindowStart == today.ToDateTime(new TimeOnly(14, 30))).UnavailableReason.Should().Be("NotReadyInTime");
        body.Windows.Where(w => w.IsAvailable).Should().OnlyContain(w => w.WindowStart >= body.EarliestReadyAt);
        body.Recommended!.WindowStart.Should().Be(today.ToDateTime(new TimeOnly(14, 45)));
    }

    [Fact]
    public async Task Given_UnknownMenuItem_When_GetRecommendation_Then_Returns404()
    {
        // Act
        var response = await StudentClient.GetAsync(Url(Tomorrow, Guid.NewGuid()));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("was not found");
    }

    [Fact]
    public async Task Given_TooManyPortions_When_GetRecommendation_Then_Returns400()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ids = Enumerable.Repeat(itemId, GetPickupRecommendationHandler.MaxCartPortions + 1).ToArray();

        // Act
        var response = await StudentClient.GetAsync(Url(Tomorrow, ids));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("at most 50 portions");
    }

    [Fact]
    public async Task Given_InvalidDate_When_GetRecommendation_Then_Returns400()
    {
        // Act
        var response = await StudentClient.GetAsync("/api/v2/menus/not-a-date/pickup-windows/recommendation");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Given_KitchenStaff_When_GetRecommendation_Then_Returns200LikeTheExistingPickupWindows()
    {
        // Act
        var response = await KitchenClient.GetAsync(Url(Tomorrow));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<GetPickupRecommendationResponse>())!.Recommended.Should().NotBeNull();
    }
}
