using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Offers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteOfferClaimRepository : IOfferClaimRepository
{
  // SQLITE_CONSTRAINT: raised when the unique index on SourceLineId rejects a second claim.
  private const int SqliteConstraintErrorCode = 19;

  private readonly CampusCanteenDbContext _context;

  public SqliteOfferClaimRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result> AddAsync(OfferClaim claim)
  {
    var claims = _context.Set<OfferClaim>();
    try
    {
      if (await claims.AnyAsync(c => c.SourceLineId == claim.SourceLineId))
      {
        return Result.Failure(AlreadyClaimed());
      }

      await claims.AddAsync(claim);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintErrorCode })
    {
      // Another request inserted the claim between our check and our INSERT.
      _context.Entry(claim).State = EntityState.Detached;
      return Result.Failure(AlreadyClaimed());
    }
    catch (Exception ex)
    {
      _context.Entry(claim).State = EntityState.Detached;
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<OfferClaim?> GetByIdAsync(Guid id)
  {
    return await _context.Set<OfferClaim>().FindAsync(id);
  }

  public async Task<IReadOnlyList<OfferClaim>> GetBySourceOrderIdsAsync(IReadOnlyCollection<Guid> sourceOrderIds)
  {
    var claims = await _context.Set<OfferClaim>()
      .AsNoTracking()
      .Where(c => sourceOrderIds.Contains(c.SourceOrderId))
      .ToListAsync();
    return claims.AsReadOnly();
  }

  public async Task<IReadOnlyList<OfferClaim>> GetByStudentIdAsync(Guid studentId)
  {
    var claims = await _context.Set<OfferClaim>()
      .AsNoTracking()
      .Where(c => c.ClaimedByStudentId == studentId)
      .ToListAsync();
    return claims.AsReadOnly();
  }

  public async Task<IReadOnlyList<OfferClaim>> GetByStatusAsync(OfferClaimStatus status)
  {
    var claims = await _context.Set<OfferClaim>()
      .AsNoTracking()
      .Where(c => c.Status == status)
      .ToListAsync();
    return claims.AsReadOnly();
  }

  public async Task<Result> UpdateAsync(OfferClaim claim)
  {
    try
    {
      var entry = _context.Entry(claim);
      if (entry.State == EntityState.Detached)
      {
        var exists = await _context.Set<OfferClaim>().AnyAsync(c => c.Id == claim.Id);
        if (!exists)
        {
          return Result.Failure(new Error("OfferClaimNotFound", $"Offer claim with ID {claim.Id} was not found"));
        }

        _context.Set<OfferClaim>().Update(claim);
      }

      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("OfferClaimConflict", "The offer claim was modified by another request. Please retry."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  private static Error AlreadyClaimed() =>
    new("OfferClaimConflict", "This offer has already been claimed by another student");
}
