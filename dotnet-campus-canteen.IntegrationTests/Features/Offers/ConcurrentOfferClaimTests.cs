using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Offers;

/// <summary>
/// Two students press "Rezervă" on the same offer at the same moment, over real HTTP. Runs on a
/// private SQLite file (see <see cref="FileDatabaseWebApplicationFactory"/>) so the outcome does not
/// depend on shared-cache locking: whatever the interleaving, exactly one 201 and one 409.
/// Repeated over several offers to exercise different interleavings.
/// </summary>
public class ConcurrentOfferClaimTests : IAsyncLifetime
{
    private FileDatabaseWebApplicationFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new FileDatabaseWebApplicationFactory();
        _ = _factory.Server; // boots the host, which applies the EF migrations to the file database
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private HttpClient ClientFor(string role, string user)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, user);
        return client;
    }

    [Fact]
    public async Task Given_TwoStudentsClaimSameOfferConcurrently_When_BothRequestsRace_Then_ExactlyOneWinsAndOtherGets409()
    {
        // Arrange
        const int rounds = 5;
        var anonymous = _factory.CreateClient();
        var itemRes = await anonymous.PostAsJsonAsync("/api/v1/kitchen/menuitem", new
        {
            Name = "Soup",
            Price = 8.00m,
            Currency = Currency.EUR,
            Ingredients = new[] { Ingredient.Tomato }
        });
        var item = await itemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        await anonymous.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.Tomato}", new { Quantity = 100 });

        var first = ClientFor(KeycloakRealmRoles.Student, "race-first");
        var second = ClientFor(KeycloakRealmRoles.Student, "race-second");
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff, "race-cook");
        (await first.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "0744300002" })).EnsureSuccessStatusCode();
        (await second.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "0744300003" })).EnsureSuccessStatusCode();

        var today = DateOnly.FromDateTime(_factory.Services.GetRequiredService<TimeProvider>().GetLocalNow().DateTime);
        var start = today.ToDateTime(new TimeOnly(12, 0));
        var offerIds = new List<Guid>();
        for (var i = 0; i < rounds; i++)
        {
            // A new owner each round: three no-shows would (correctly) suspend one owner.
            var owner = ClientFor(KeycloakRealmRoles.Student, $"race-owner-{i}");
            (await owner.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = $"074430010{i}" })).EnsureSuccessStatusCode();
            var orderRes = await owner.PostAsJsonAsync("/api/v2/me/orders", new
            {
                PickupWindow = new { Start = start, End = start.AddMinutes(15) },
                Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
            });
            orderRes.StatusCode.Should().Be(HttpStatusCode.Created, await orderRes.Content.ReadAsStringAsync());
            var order = await orderRes.Content.ReadFromJsonAsync<CreateOrderResponse>();
            (await kitchen.PostAsync($"/api/v2/kitchen/orders/{order!.Id}/no-show", null)).EnsureSuccessStatusCode();
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
            offerIds.Add((await db.Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id)).Lines[0].Id);
        }

        foreach (var offerId in offerIds)
        {
            // Act
            var responses = await Task.WhenAll(
                first.PostAsync($"/api/v2/me/offers/{offerId}/claim", null),
                second.PostAsync($"/api/v2/me/offers/{offerId}/claim", null));

            // Assert
            responses.Select(r => r.StatusCode).Should().BeEquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
            var loser = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
            (await loser.Content.ReadAsStringAsync()).Should().Contain("already been claimed");
        }

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        var claims = await verifyDb.Set<OfferClaim>().AsNoTracking().ToListAsync();
        claims.Should().HaveCount(rounds);
        claims.Select(c => c.SourceLineId).Should().OnlyHaveUniqueItems().And.BeEquivalentTo(offerIds);
    }
}
