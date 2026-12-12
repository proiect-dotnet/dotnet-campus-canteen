using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Offers;

public interface IOfferClaimRepository
{
  /// <summary>Fails with <c>OfferClaimConflict</c> when the source order line is already claimed.</summary>
  Task<Result> AddAsync(OfferClaim claim);
  Task<OfferClaim?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<OfferClaim>> GetBySourceOrderIdsAsync(IReadOnlyCollection<Guid> sourceOrderIds);
  Task<IReadOnlyList<OfferClaim>> GetByStudentIdAsync(Guid studentId);
  Task<IReadOnlyList<OfferClaim>> GetByStatusAsync(OfferClaimStatus status);
  Task<Result> UpdateAsync(OfferClaim claim);
}
