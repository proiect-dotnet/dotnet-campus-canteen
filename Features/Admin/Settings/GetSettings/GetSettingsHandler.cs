using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Offers;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Students;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using dotnet_campus_canteen.Infrastructure.Settings;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Admin.Settings.GetSettings;

/// <summary>
/// Returns every editable section with its EFFECTIVE (overlaid) value. Reads through
/// <see cref="IOptionsSnapshot{T}"/> so a stored override written earlier in the process is
/// already reflected without a restart, and reports which keys are overridden by querying the store.
/// </summary>
public class GetSettingsHandler : IQueryHandler<GetSettingsQuery, SettingsResponse>
{
  private readonly IOptionsSnapshot<PickupWindowOptions> _pickupWindow;
  private readonly IOptionsSnapshot<OrdersOptions> _orders;
  private readonly IOptionsSnapshot<ReadyTimeOptions> _readyTime;
  private readonly IOptionsSnapshot<LastMinuteOfferOptions> _offers;
  private readonly IOptionsSnapshot<NoShowPenaltyOptions> _noShow;
  private readonly IOptionsSnapshot<DataSeedingOptions> _seeding;
  private readonly ISettingsStore _store;

  public GetSettingsHandler(
    IOptionsSnapshot<PickupWindowOptions> pickupWindow,
    IOptionsSnapshot<OrdersOptions> orders,
    IOptionsSnapshot<ReadyTimeOptions> readyTime,
    IOptionsSnapshot<LastMinuteOfferOptions> offers,
    IOptionsSnapshot<NoShowPenaltyOptions> noShow,
    IOptionsSnapshot<DataSeedingOptions> seeding,
    ISettingsStore store)
  {
    _pickupWindow = pickupWindow;
    _orders = orders;
    _readyTime = readyTime;
    _offers = offers;
    _noShow = noShow;
    _seeding = seeding;
    _store = store;
  }

  public async Task<Result<SettingsResponse>> HandleAsync(GetSettingsQuery query)
  {
    var overrides = await _store.GetAllAsync();
    var response = SettingsResponseFactory.Build(
      _pickupWindow.Value,
      _orders.Value,
      _readyTime.Value,
      _offers.Value,
      _noShow.Value,
      _seeding.Value,
      overrides.Keys.ToList());

    return Result.Success(response);
  }
}
