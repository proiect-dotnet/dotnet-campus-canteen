using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class GetStudentPenaltyStatusTests : IntegrationTestBase
{
    private HttpClient CreateClientWithClock(FakeTimeProvider clock) =>
        Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            var descriptors = s.Where(d => d.ServiceType == typeof(TimeProvider)).ToList();
            foreach (var d in descriptors)
            {
                s.Remove(d);
            }

            s.AddSingleton<TimeProvider>(clock);
        })).CreateClient();

    private static async Task<(Guid studentId, Guid menuItemId)> SeedStudentAndMenuItemAsync(
        HttpClient client,
        string phoneNumber)
    {
        var studentResponse = await client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Penalty", LastName = "Viewer", PhoneNumber = phoneNumber });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Salad", Price = 4.00m, Currency = Currency.EUR });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        return (student!.Id, item!.Id);
    }

    private static async Task CreateAndMarkNoShowAsync(
        HttpClient client,
        Guid studentId,
        Guid menuItemId,
        DateTime pickupStart)
    {
        var orderResponse = await client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = studentId,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        });
        orderResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await orderResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();

        var noShowResponse = await client.PostAsync($"/api/v1/kitchen/orders/{order!.Id}/no-show", null);
        noShowResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_NonExistentStudent_When_GetPenaltyStatus_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.GetAsync($"/api/v1/students/{nonExistentId}/penalty-status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        dbScope.Db.Students.Any(s => s.Id == nonExistentId).Should().BeFalse();
    }

    [Fact]
    public async Task Given_StudentWith2RecentNoShows_When_GetPenaltyStatus_Then_Returns200NotRestricted()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
        var client = CreateClientWithClock(clock);
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync(client, "0700000101");

        var pickupStart = clock.GetUtcNow().UtcDateTime.AddHours(2);
        await CreateAndMarkNoShowAsync(client, studentId, menuItemId, pickupStart);
        await CreateAndMarkNoShowAsync(client, studentId, menuItemId, pickupStart);

        // Act
        var response = await client.GetAsync($"/api/v1/students/{studentId}/penalty-status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetStudentPenaltyStatusResponse>();
        body.Should().Be(new GetStudentPenaltyStatusResponse(false, 2, null));

        using var dbScope = CreateDbScope();
        dbScope.Db.Orders.Count(o => o.StudentId == studentId && o.Status == OrderStatus.NoShow).Should().Be(2);
    }

    [Fact]
    public async Task Given_StudentWith3RecentNoShows_When_GetPenaltyStatus_Then_Returns200RestrictedWithExpiryDate()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
        var client = CreateClientWithClock(clock);
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync(client, "0700000102");

        var pickupStart = clock.GetUtcNow().UtcDateTime.AddHours(2);
        await CreateAndMarkNoShowAsync(client, studentId, menuItemId, pickupStart);
        clock.Advance(TimeSpan.FromMinutes(2));
        await CreateAndMarkNoShowAsync(client, studentId, menuItemId, pickupStart);
        clock.Advance(TimeSpan.FromMinutes(3));
        await CreateAndMarkNoShowAsync(client, studentId, menuItemId, pickupStart);

        var expectedRestrictedUntil = clock.GetUtcNow().AddDays(7);

        // Act
        var response = await client.GetAsync($"/api/v1/students/{studentId}/penalty-status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetStudentPenaltyStatusResponse>();
        body.Should().Be(new GetStudentPenaltyStatusResponse(true, 3, expectedRestrictedUntil));

        using var dbScope = CreateDbScope();
        dbScope.Db.Orders.Count(o => o.StudentId == studentId && o.Status == OrderStatus.NoShow).Should().Be(3);
    }

    [Fact]
    public async Task Given_StudentWith3NoShowsAnd8DaysElapsed_When_GetPenaltyStatus_Then_Returns200NotRestricted()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
        var client = CreateClientWithClock(clock);
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync(client, "0700000103");

        var pickupStart = clock.GetUtcNow().UtcDateTime.AddHours(2);
        await CreateAndMarkNoShowAsync(client, studentId, menuItemId, pickupStart);
        await CreateAndMarkNoShowAsync(client, studentId, menuItemId, pickupStart);
        await CreateAndMarkNoShowAsync(client, studentId, menuItemId, pickupStart);

        clock.Advance(TimeSpan.FromDays(8));

        // Act
        var response = await client.GetAsync($"/api/v1/students/{studentId}/penalty-status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetStudentPenaltyStatusResponse>();
        body.Should().Be(new GetStudentPenaltyStatusResponse(false, 3, null));

        using var dbScope = CreateDbScope();
        dbScope.Db.Orders.Count(o => o.StudentId == studentId && o.Status == OrderStatus.NoShow).Should().Be(3);
    }
}
