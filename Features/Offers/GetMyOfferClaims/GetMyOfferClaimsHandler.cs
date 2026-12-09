using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Me;

namespace dotnet_campus_canteen.Features.Offers.GetMyOfferClaims;

public class GetMyOfferClaimsHandler : IQueryHandler<GetMyOfferClaimsQuery, IReadOnlyList<OfferClaimResponse>>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IOfferClaimRepository _claimRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly ILogger<GetMyOfferClaimsHandler> _logger;

  public GetMyOfferClaimsHandler(
      IStudentAccountRepository accountRepo,
      IOfferClaimRepository claimRepo,
      IMenuItemRepository menuItemRepo,
      ILogger<GetMyOfferClaimsHandler> logger)
  {
    _accountRepo = accountRepo;
    _claimRepo = claimRepo;
    _menuItemRepo = menuItemRepo;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<OfferClaimResponse>>> HandleAsync(GetMyOfferClaimsQuery query)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot list offer claims for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<IReadOnlyList<OfferClaimResponse>>(studentId.Error!);
    }

    _logger.LogInformation("Fetching offer claims for Student {StudentId}", studentId.Value);

    var claims = await _claimRepo.GetByStudentIdAsync(studentId.Value);
    var names = (await _menuItemRepo.GetByIdsAsync(claims.Select(c => c.MenuItemId).Distinct().ToList()))
      .ToDictionary(m => m.Id, m => m.Name);

    var response = claims
      .OrderByDescending(c => c.ClaimedAt)
      .Select(c => OfferClaimMapping.ToResponse(c, names.GetValueOrDefault(c.MenuItemId, OfferClaimMapping.UnknownName)))
      .ToList()
      .AsReadOnly();

    return Result.Success<IReadOnlyList<OfferClaimResponse>>(response);
  }
}
