using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Offers.GetKitchenOfferClaims;

/// <summary>Today's reserved offers that have not been picked up yet, oldest first.</summary>
public class GetKitchenOfferClaimsHandler : IQueryHandler<GetKitchenOfferClaimsQuery, IReadOnlyList<GetKitchenOfferClaimsResponse>>
{
  private readonly IOfferClaimRepository _claimRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<GetKitchenOfferClaimsHandler> _logger;

  public GetKitchenOfferClaimsHandler(
      IOfferClaimRepository claimRepo,
      IMenuItemRepository menuItemRepo,
      IStudentRepository studentRepo,
      TimeProvider timeProvider,
      ILogger<GetKitchenOfferClaimsHandler> logger)
  {
    _claimRepo = claimRepo;
    _menuItemRepo = menuItemRepo;
    _studentRepo = studentRepo;
    _timeProvider = timeProvider;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetKitchenOfferClaimsResponse>>> HandleAsync(GetKitchenOfferClaimsQuery query)
  {
    _logger.LogInformation("Fetching reserved offer claims awaiting pickup");

    var zone = _timeProvider.LocalTimeZone;
    var today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
    var claims = (await _claimRepo.GetByStatusAsync(OfferClaimStatus.Reserved))
      .Where(c => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(c.ClaimedAt, zone).DateTime) == today)
      .OrderBy(c => c.ClaimedAt)
      .ToList();

    var names = (await _menuItemRepo.GetByIdsAsync(claims.Select(c => c.MenuItemId).Distinct().ToList()))
      .ToDictionary(m => m.Id, m => m.Name);

    var students = new Dictionary<Guid, string>();
    foreach (var studentId in claims.Select(c => c.ClaimedByStudentId).Distinct())
    {
      var student = await _studentRepo.GetByIdAsync(studentId);
      students[studentId] = student is null ? OfferClaimMapping.UnknownName : $"{student.FirstName} {student.LastName}";
    }

    var response = claims
      .Select(c => new GetKitchenOfferClaimsResponse(
        c.Id,
        c.SourceOrderId,
        c.MenuItemId,
        names.GetValueOrDefault(c.MenuItemId, OfferClaimMapping.UnknownName),
        c.Quantity,
        c.OfferPrice,
        c.Currency,
        c.ClaimedByStudentId,
        students[c.ClaimedByStudentId],
        c.ClaimedAt))
      .ToList()
      .AsReadOnly();

    return Result.Success<IReadOnlyList<GetKitchenOfferClaimsResponse>>(response);
  }
}
