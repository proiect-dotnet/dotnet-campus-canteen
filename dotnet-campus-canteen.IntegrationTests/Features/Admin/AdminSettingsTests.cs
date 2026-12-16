using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Features.Admin.Settings;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Infrastructure.Settings;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DomainCurrency = dotnet_campus_canteen.Domain.MenuItems.Currency;

namespace dotnet_campus_canteen.Tests.Features.Admin;

/// <summary>
/// End-to-end tests for the runtime operational-settings admin endpoints. Each asserts HTTP status,
/// response body, and DB state. The headline test proves the SQLite overlay takes effect live: after
/// PUT Orders:OrderCutoffHour, a subsequent CreateOrder on the SAME host observes the new cutoff with
/// no restart.
/// </summary>
public class AdminSettingsTests : IntegrationTestBase
{
  [Fact]
  public async Task Given_NoOverrides_When_GetSettings_Then_ReturnsAppsettingsDefaults()
  {
    var response = await Client.GetAsync("/api/v1/admin/settings");

    response.StatusCode.Should().Be(HttpStatusCode.OK);
    var body = await response.Content.ReadFromJsonAsync<SettingsResponse>();
    body.Should().NotBeNull();

    // Values from appsettings.json (no overrides stored yet).
    body!.Orders.OrderCutoffHour.Should().Be(10);
    body.Orders.OrderCutoffMinute.Should().Be(0);
    body.PickupWindow.MaxOrdersPerWindow.Should().Be(20);
    body.ReadyTime.AlmostReadyThresholdMinutes.Should().Be(3);
    body.LastMinuteOffers.DiscountPercent.Should().Be(50);
    body.NoShowPenalty.NoShowThreshold.Should().Be(3);
    body.DataSeeding.LunchHours.Should().BeEquivalentTo(new[] { 11, 12, 13 });
    body.OverriddenKeys.Should().BeEmpty();

    using var dbScope = CreateDbScope();
    (await dbScope.Db.AppSettings.CountAsync()).Should().Be(0);
  }

  [Fact]
  public async Task Given_ValidUpdate_When_PutThenGet_Then_EffectiveValuesUpdatedAndPersisted()
  {
    var request = new UpdateSettingsRequest(
      PickupWindow: new UpdatePickupWindowDto(25),
      Orders: new UpdateOrdersDto(9, 30),
      ReadyTime: new UpdateReadyTimeDto(5, false, 45),
      LastMinuteOffers: new UpdateLastMinuteOffersDto(40, 90),
      NoShowPenalty: new UpdateNoShowPenaltyDto(5, 14, 10),
      DataSeeding: new UpdateDataSeedingDto(new[] { 11, 12 }, new[] { 18, 19 }, new[] { 0, 30 }));

    var putResponse = await Client.PutAsJsonAsync("/api/v1/admin/settings", request);
    putResponse.StatusCode.Should().Be(HttpStatusCode.OK);

    var putBody = await putResponse.Content.ReadFromJsonAsync<SettingsResponse>();
    putBody!.Orders.OrderCutoffHour.Should().Be(9);
    putBody.Orders.OrderCutoffMinute.Should().Be(30);
    putBody.PickupWindow.MaxOrdersPerWindow.Should().Be(25);
    putBody.ReadyTime.BackgroundCheckEnabled.Should().BeFalse();
    putBody.DataSeeding.DinnerHours.Should().BeEquivalentTo(new[] { 18, 19 });
    putBody.OverriddenKeys.Should().Contain("Orders:OrderCutoffHour");

    // GET reflects the same effective values (overlay read per request).
    var getResponse = await Client.GetAsync("/api/v1/admin/settings");
    var getBody = await getResponse.Content.ReadFromJsonAsync<SettingsResponse>();
    getBody!.Orders.OrderCutoffHour.Should().Be(9);
    getBody.NoShowPenalty.LookbackWindowDays.Should().Be(14);

    // DB state: one row per changed key.
    using var dbScope = CreateDbScope();
    var rows = await dbScope.Db.AppSettings.AsNoTracking().ToListAsync();
    rows.Should().Contain(r => r.Key == "Orders:OrderCutoffHour" && r.Value == "9");
    rows.Should().Contain(r => r.Key == "DataSeeding:LunchHours" && r.Value == "[11,12]");
  }

  [Fact]
  public async Task Given_InvalidUpdate_When_Put_Then_Returns400AndNothingPersisted()
  {
    // OrderCutoffHour 24 is out of [0, 23]: the whole request is rejected, nothing persisted.
    var request = new UpdateSettingsRequest(
      PickupWindow: null,
      Orders: new UpdateOrdersDto(24, 0),
      ReadyTime: null,
      LastMinuteOffers: null,
      NoShowPenalty: null,
      DataSeeding: null);

    var response = await Client.PutAsJsonAsync("/api/v1/admin/settings", request);
    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

    using var dbScope = CreateDbScope();
    (await dbScope.Db.AppSettings.CountAsync()).Should().Be(0);

    // Effective settings unchanged (still the default).
    var getBody = await (await Client.GetAsync("/api/v1/admin/settings"))
      .Content.ReadFromJsonAsync<SettingsResponse>();
    getBody!.Orders.OrderCutoffHour.Should().Be(10);
  }

  [Fact]
  public async Task Given_EmptyDataSeedingArray_When_Put_Then_Returns400()
  {
    var request = new UpdateSettingsRequest(
      null, null, null, null, null,
      new UpdateDataSeedingDto(Array.Empty<int>(), null, null));

    var response = await Client.PutAsJsonAsync("/api/v1/admin/settings", request);
    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
  }

  [Fact]
  public async Task Given_CutoffChangedViaPut_When_CreateOrderSameDay_Then_NewCutoffIsHonoredWithoutRestart()
  {
    // The factory's clock is fixed at 09:00 local; the default cutoff is 10:00, so a same-day order
    // placed now is allowed. We then move the cutoff to 08:00 via the admin endpoint and show that a
    // subsequent same-day order is rejected — on the SAME running host, no restart.
    var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();

    // 1) Before the change: same-day order succeeds (now 09:00 < cutoff 10:00).
    var firstResponse = await Client.PostAsJsonAsync("/api/v1/orders", SameDayOrder(studentId, menuItemId));
    firstResponse.StatusCode.Should().Be(HttpStatusCode.Created);

    // 2) Move the cutoff earlier than "now".
    var putResponse = await Client.PutAsJsonAsync("/api/v1/admin/settings",
      new UpdateSettingsRequest(null, new UpdateOrdersDto(8, 0), null, null, null, null));
    putResponse.StatusCode.Should().Be(HttpStatusCode.OK);

    // 3) After the change: same-day order is rejected because the new cutoff (08:00) has passed.
    var secondResponse = await Client.PostAsJsonAsync("/api/v1/orders", SameDayOrder(studentId, menuItemId));
    secondResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    var message = await secondResponse.Content.ReadAsStringAsync();
    message.Should().Contain("Orders close");

    // The overlay is really driving this: the stored override exists and is read per request.
    using var dbScope = CreateDbScope();
    (await dbScope.Db.AppSettings.AnyAsync(r => r.Key == "Orders:OrderCutoffHour" && r.Value == "8"))
      .Should().BeTrue();
  }

  private async Task<(Guid studentId, Guid menuItemId)> SeedStudentAndMenuItemAsync()
  {
    var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
      new { FirstName = "Test", LastName = "Student", PhoneNumber = "0700000001" });
    var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

    var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
      new { Name = "Test Item", Price = 5.00m, Currency = DomainCurrency.EUR });
    var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

    return (student!.Id, item!.Id);
  }

  // A pickup window later today (local), so the same-day cutoff check applies.
  private static object SameDayOrder(Guid studentId, Guid menuItemId)
  {
    var today = DateTime.Now.Date.AddHours(12);
    return new
    {
      StudentId = studentId,
      PickupWindow = new { Start = today, End = today.AddMinutes(15) },
      Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } },
    };
  }
}
