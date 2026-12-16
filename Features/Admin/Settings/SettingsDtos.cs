namespace dotnet_campus_canteen.Features.Admin.Settings;

// Response DTOs: the EFFECTIVE (overlaid) settings grouped by section. Each section carries
// an "overridden" flag per field so the UI can show whether a value is the appsettings default
// or a stored override. The PUT request mirrors the same shape; all fields are optional so the
// UI can send a partial or whole document.

public record PickupWindowSettingsDto(int MaxOrdersPerWindow);

public record OrdersSettingsDto(int OrderCutoffHour, int OrderCutoffMinute);

public record ReadyTimeSettingsDto(
  int AlmostReadyThresholdMinutes,
  bool BackgroundCheckEnabled,
  int BackgroundCheckIntervalSeconds);

public record LastMinuteOffersSettingsDto(int DiscountPercent, int OfferDurationMinutes);

public record NoShowPenaltySettingsDto(
  int NoShowThreshold,
  int LookbackWindowDays,
  int PenaltyDurationDays);

public record DataSeedingSettingsDto(
  IReadOnlyList<int> LunchHours,
  IReadOnlyList<int> DinnerHours,
  IReadOnlyList<int> SlotMinutes);

/// <summary>
/// The full effective-settings document returned by GET and PUT. "OverriddenKeys" lists the
/// config keys (e.g. "Orders:OrderCutoffHour") that currently have a stored override; any key
/// not listed is using its appsettings.json default.
/// </summary>
public record SettingsResponse(
  PickupWindowSettingsDto PickupWindow,
  OrdersSettingsDto Orders,
  ReadyTimeSettingsDto ReadyTime,
  LastMinuteOffersSettingsDto LastMinuteOffers,
  NoShowPenaltySettingsDto NoShowPenalty,
  DataSeedingSettingsDto DataSeeding,
  IReadOnlyList<string> OverriddenKeys);

// Request DTOs for the whole-document PUT. Every section and every field is optional (nullable)
// so a caller may send only the sections/fields it wants to change; omitted fields keep their
// current effective value and are not persisted as overrides.

public record UpdatePickupWindowDto(int? MaxOrdersPerWindow);

public record UpdateOrdersDto(int? OrderCutoffHour, int? OrderCutoffMinute);

public record UpdateReadyTimeDto(
  int? AlmostReadyThresholdMinutes,
  bool? BackgroundCheckEnabled,
  int? BackgroundCheckIntervalSeconds);

public record UpdateLastMinuteOffersDto(int? DiscountPercent, int? OfferDurationMinutes);

public record UpdateNoShowPenaltyDto(
  int? NoShowThreshold,
  int? LookbackWindowDays,
  int? PenaltyDurationDays);

public record UpdateDataSeedingDto(
  IReadOnlyList<int>? LunchHours,
  IReadOnlyList<int>? DinnerHours,
  IReadOnlyList<int>? SlotMinutes);

public record UpdateSettingsRequest(
  UpdatePickupWindowDto? PickupWindow,
  UpdateOrdersDto? Orders,
  UpdateReadyTimeDto? ReadyTime,
  UpdateLastMinuteOffersDto? LastMinuteOffers,
  UpdateNoShowPenaltyDto? NoShowPenalty,
  UpdateDataSeedingDto? DataSeeding);
