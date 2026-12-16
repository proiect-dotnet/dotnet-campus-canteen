using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Me;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Offers.GetMyOffers;

public class GetMyOffersHandler : IQueryHandler<GetMyOffersQuery, IReadOnlyList<GetMyOffersResponse>>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly IOfferClaimRepository _claimRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly TimeProvider _timeProvider;
  private readonly LastMinuteOfferOptions _options;
  private readonly ILogger<GetMyOffersHandler> _logger;

  public GetMyOffersHandler(
      IStudentAccountRepository accountRepo,
      IOrderRepository orderRepo,
      IOfferClaimRepository claimRepo,
      IMenuItemRepository menuItemRepo,
      TimeProvider timeProvider,
      ILogger<GetMyOffersHandler> logger,
      IOptionsSnapshot<LastMinuteOfferOptions>? options = null)
  {
    _accountRepo = accountRepo;
    _orderRepo = orderRepo;
    _claimRepo = claimRepo;
    _menuItemRepo = menuItemRepo;
    _timeProvider = timeProvider;
    _logger = logger;
    _options = options?.Value ?? new LastMinuteOfferOptions();
  }

  public async Task<Result<IReadOnlyList<GetMyOffersResponse>>> HandleAsync(GetMyOffersQuery query)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot list last-minute offers for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<IReadOnlyList<GetMyOffersResponse>>(studentId.Error!);
    }

    _logger.LogInformation("Fetching last-minute offers for Student {StudentId}", studentId.Value);

    var now = _timeProvider.GetUtcNow();
    var openOffers = (await LastMinuteOfferSource.GetAllOffersAsync(_orderRepo, _options, _timeProvider))
      .Where(o => o.IsAvailableAt(now) && o.OwnerStudentId != studentId.Value)
      .ToList();

    if (openOffers.Count == 0)
    {
      return Result.Success<IReadOnlyList<GetMyOffersResponse>>([]);
    }

    var claims = await _claimRepo.GetBySourceOrderIdsAsync(openOffers.Select(o => o.SourceOrderId).Distinct().ToList());
    var claimedLineIds = claims.Select(c => c.SourceLineId).ToHashSet();

    var menuItems = (await _menuItemRepo.GetByIdsAsync(openOffers.Select(o => o.MenuItemId).Distinct().ToList()))
      .ToDictionary(m => m.Id);

    var discountPercent = _options.GetEffectiveDiscountPercent();
    var response = openOffers
      .Where(o => !claimedLineIds.Contains(o.OfferId) && menuItems.ContainsKey(o.MenuItemId))
      .OrderBy(o => o.ExpiresAt)
      .Select(o =>
      {
        var menuItem = menuItems[o.MenuItemId];
        return new GetMyOffersResponse(
          o.OfferId,
          o.MenuItemId,
          menuItem.Name,
          string.IsNullOrWhiteSpace(menuItem.ImgUrl) ? null : menuItem.ImgUrl,
          o.Quantity,
          o.RemovedIngredients,
          menuItem.GetAllergens(o.RemovedIngredients),
          o.OriginalPrice.Value,
          o.OfferPrice.Value,
          o.OfferPrice.Currency,
          discountPercent,
          o.ExpiresAt);
      })
      .ToList()
      .AsReadOnly();

    return Result.Success<IReadOnlyList<GetMyOffersResponse>>(response);
  }
}
