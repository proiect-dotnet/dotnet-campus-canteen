using dotnet_campus_canteen.Features.Offers;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Students;
using dotnet_campus_canteen.Infrastructure.DataSeeding;

namespace dotnet_campus_canteen.Features.Admin.Settings;

/// <summary>
/// Builds the effective-settings response from the overlaid option snapshots plus the set of
/// stored override keys. Shared by the GET and PUT handlers so both return an identical shape.
/// </summary>
public static class SettingsResponseFactory
{
  public static SettingsResponse Build(
    PickupWindowOptions pickupWindow,
    OrdersOptions orders,
    ReadyTimeOptions readyTime,
    LastMinuteOfferOptions offers,
    NoShowPenaltyOptions noShow,
    DataSeedingOptions seeding,
    IReadOnlyCollection<string> overriddenKeys)
  {
    return new SettingsResponse(
      new PickupWindowSettingsDto(pickupWindow.MaxOrdersPerWindow),
      new OrdersSettingsDto(orders.OrderCutoffHour, orders.OrderCutoffMinute),
      new ReadyTimeSettingsDto(
        readyTime.AlmostReadyThresholdMinutes,
        readyTime.BackgroundCheckEnabled,
        readyTime.BackgroundCheckIntervalSeconds),
      new LastMinuteOffersSettingsDto(offers.DiscountPercent, offers.OfferDurationMinutes),
      new NoShowPenaltySettingsDto(noShow.NoShowThreshold, noShow.LookbackWindowDays, noShow.PenaltyDurationDays),
      new DataSeedingSettingsDto(seeding.LunchHours, seeding.DinnerHours, seeding.SlotMinutes),
      overriddenKeys
        .Where(k => SettingsCatalog.AllFields.Any(f => string.Equals(f.Key, k, StringComparison.OrdinalIgnoreCase)))
        .OrderBy(k => k, StringComparer.Ordinal)
        .ToList());
  }
}
