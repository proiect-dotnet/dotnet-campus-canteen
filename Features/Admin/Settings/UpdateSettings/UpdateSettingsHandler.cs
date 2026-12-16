using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Offers;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Students;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using dotnet_campus_canteen.Infrastructure.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Admin.Settings.UpdateSettings;

/// <summary>
/// Validates every supplied field against the centralized bounds, persists the valid overrides,
/// then raises the overlay reload signal so the new values take effect immediately (no restart).
/// Returns the new EFFECTIVE settings, re-read in a fresh scope so the just-written overlay is
/// reflected. Validation is all-or-nothing: a single out-of-range field fails the whole request
/// and nothing is persisted.
/// </summary>
public class UpdateSettingsHandler : ICommandHandler<UpdateSettingsCommand, SettingsResponse>
{
  private readonly ISettingsStore _store;
  private readonly SettingsReloadSignal _reloadSignal;
  private readonly IServiceScopeFactory _scopeFactory;

  public UpdateSettingsHandler(
    ISettingsStore store,
    SettingsReloadSignal reloadSignal,
    IServiceScopeFactory scopeFactory)
  {
    _store = store;
    _reloadSignal = reloadSignal;
    _scopeFactory = scopeFactory;
  }

  public async Task<Result<SettingsResponse>> HandleAsync(UpdateSettingsCommand command)
  {
    var request = command.Request;
    var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    var collected = CollectOverrides(request, overrides);
    if (collected.IsFailure)
    {
      return Result.Failure<SettingsResponse>(collected.Error!);
    }

    // Persist the validated overrides, then re-read the effective settings in a new scope so the
    // overlay reload is observed by a fresh IOptionsSnapshot.
    var upsertResult = await _store.UpsertAsync(overrides);
    if (upsertResult.IsFailure)
    {
      return Result.Failure<SettingsResponse>(upsertResult.Error!);
    }

    _reloadSignal.Trigger();

    var response = await ReadEffectiveAsync();
    return Result.Success(response);
  }

  // Validates each supplied field and accumulates its store string. Returns the first failure.
  private static Result CollectOverrides(UpdateSettingsRequest request, Dictionary<string, string> overrides)
  {
    if (request.PickupWindow is { } pw)
    {
      var r = AddInt(overrides, SettingsCatalog.MaxOrdersPerWindow, pw.MaxOrdersPerWindow);
      if (r.IsFailure) return r;
    }

    if (request.Orders is { } o)
    {
      var r1 = AddInt(overrides, SettingsCatalog.OrderCutoffHour, o.OrderCutoffHour);
      if (r1.IsFailure) return r1;
      var r2 = AddInt(overrides, SettingsCatalog.OrderCutoffMinute, o.OrderCutoffMinute);
      if (r2.IsFailure) return r2;
    }

    if (request.ReadyTime is { } rt)
    {
      var r1 = AddInt(overrides, SettingsCatalog.AlmostReadyThresholdMinutes, rt.AlmostReadyThresholdMinutes);
      if (r1.IsFailure) return r1;
      if (rt.BackgroundCheckEnabled is { } enabled)
      {
        overrides[SettingsCatalog.BackgroundCheckEnabled.Key] =
          SettingsValidator.ValidateBool(SettingsCatalog.BackgroundCheckEnabled, enabled).Value;
      }
      var r2 = AddInt(overrides, SettingsCatalog.BackgroundCheckIntervalSeconds, rt.BackgroundCheckIntervalSeconds);
      if (r2.IsFailure) return r2;
    }

    if (request.LastMinuteOffers is { } lmo)
    {
      var r1 = AddInt(overrides, SettingsCatalog.DiscountPercent, lmo.DiscountPercent);
      if (r1.IsFailure) return r1;
      var r2 = AddInt(overrides, SettingsCatalog.OfferDurationMinutes, lmo.OfferDurationMinutes);
      if (r2.IsFailure) return r2;
    }

    if (request.NoShowPenalty is { } nsp)
    {
      var r1 = AddInt(overrides, SettingsCatalog.NoShowThreshold, nsp.NoShowThreshold);
      if (r1.IsFailure) return r1;
      var r2 = AddInt(overrides, SettingsCatalog.LookbackWindowDays, nsp.LookbackWindowDays);
      if (r2.IsFailure) return r2;
      var r3 = AddInt(overrides, SettingsCatalog.PenaltyDurationDays, nsp.PenaltyDurationDays);
      if (r3.IsFailure) return r3;
    }

    if (request.DataSeeding is { } ds)
    {
      var r1 = AddIntArray(overrides, SettingsCatalog.LunchHours, ds.LunchHours);
      if (r1.IsFailure) return r1;
      var r2 = AddIntArray(overrides, SettingsCatalog.DinnerHours, ds.DinnerHours);
      if (r2.IsFailure) return r2;
      var r3 = AddIntArray(overrides, SettingsCatalog.SlotMinutes, ds.SlotMinutes);
      if (r3.IsFailure) return r3;
    }

    return Result.Success();
  }

  private static Result AddInt(Dictionary<string, string> overrides, SettingsCatalog.FieldSpec spec, int? value)
  {
    if (value is not { } v)
    {
      return Result.Success();
    }

    var result = SettingsValidator.ValidateInt(spec, v);
    if (result.IsFailure)
    {
      return Result.Failure(result.Error!);
    }

    overrides[spec.Key] = result.Value;
    return Result.Success();
  }

  private static Result AddIntArray(Dictionary<string, string> overrides, SettingsCatalog.FieldSpec spec, IReadOnlyList<int>? values)
  {
    if (values is null)
    {
      return Result.Success();
    }

    var result = SettingsValidator.ValidateIntArray(spec, values);
    if (result.IsFailure)
    {
      return Result.Failure(result.Error!);
    }

    overrides[spec.Key] = result.Value;
    return Result.Success();
  }

  private async Task<SettingsResponse> ReadEffectiveAsync()
  {
    using var scope = _scopeFactory.CreateScope();
    var sp = scope.ServiceProvider;
    var store = sp.GetRequiredService<ISettingsStore>();
    var overrides = await store.GetAllAsync();

    return SettingsResponseFactory.Build(
      sp.GetRequiredService<IOptionsSnapshot<PickupWindowOptions>>().Value,
      sp.GetRequiredService<IOptionsSnapshot<OrdersOptions>>().Value,
      sp.GetRequiredService<IOptionsSnapshot<ReadyTimeOptions>>().Value,
      sp.GetRequiredService<IOptionsSnapshot<LastMinuteOfferOptions>>().Value,
      sp.GetRequiredService<IOptionsSnapshot<NoShowPenaltyOptions>>().Value,
      sp.GetRequiredService<IOptionsSnapshot<DataSeedingOptions>>().Value,
      overrides.Keys.ToList());
  }
}
