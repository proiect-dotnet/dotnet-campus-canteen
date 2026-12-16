using System.Data.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Infrastructure;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Pins the "two students, one offer" guarantee against a real SQLite database without relying on
/// timing. A SaveChanges interceptor inserts a competing claim for the same offer exactly between the
/// repository's "already claimed?" check and its INSERT — the worst possible interleaving of two
/// simultaneous requests — so the unique index on SourceLineId is what must reject the second claim.
/// One private in-memory connection is used (no Cache=Shared), so nothing here can be flaky.
/// </summary>
public class OfferClaimRepositoryTests : IDisposable
{
  private readonly SqliteConnection _connection;

  public OfferClaimRepositoryTests()
  {
    _connection = new SqliteConnection("Data Source=:memory:");
    _connection.Open();

    using var context = NewContext();
    context.Database.EnsureCreated();
  }

  public void Dispose() => _connection.Dispose();

  private CampusCanteenDbContext NewContext(params IInterceptor[] interceptors)
  {
    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(_connection)
      .AddInterceptors(interceptors)
      .Options;
    return new CampusCanteenDbContext(options);
  }

  private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 30, 0, TimeSpan.Zero);

  private static LastMinuteOffer Offer(Guid lineId) =>
    new(lineId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, Array.Empty<Ingredient>(),
      new Price(10m, Currency.EUR), new Price(5m, Currency.EUR), Now.AddMinutes(-10), Now.AddMinutes(50));

  private static OfferClaim Claim(LastMinuteOffer offer) =>
    OfferClaim.Create(Guid.NewGuid(), offer, Guid.NewGuid(), Guid.NewGuid(), Now).Value;

  /// <summary>Right before the repository's INSERT, another "request" stores a claim for the same offer.</summary>
  private sealed class CompetingClaimInterceptor : SaveChangesInterceptor
  {
    private readonly Func<Task> _insertCompetitor;
    private bool _fired;

    public CompetingClaimInterceptor(Func<Task> insertCompetitor) => _insertCompetitor = insertCompetitor;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
      DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
      if (!_fired)
      {
        _fired = true;
        await _insertCompetitor();
      }

      return result;
    }
  }

  [Fact]
  public async Task Given_CompetingClaimInsertedAfterCheck_When_AddAsync_Then_UniqueIndexWinsAndRepositoryReturnsConflictMappedTo409()
  {
    // Arrange
    var offer = Offer(Guid.NewGuid());
    var winner = Claim(offer);
    var loser = Claim(offer);
    var interceptor = new CompetingClaimInterceptor(async () =>
    {
      await using var other = NewContext();
      other.Set<OfferClaim>().Add(winner);
      await other.SaveChangesAsync();
    });
    await using var context = NewContext(interceptor);
    var repository = new SqliteOfferClaimRepository(context);

    // Act
    var result = await repository.AddAsync(loser);

    // Assert
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("OfferClaimConflict");
    result.Error.GetKind().Should().Be(ErrorKind.Conflict);
    context.Entry(loser).State.Should().Be(EntityState.Detached);
    await using var verify = NewContext();
    (await verify.Set<OfferClaim>().SingleAsync()).Id.Should().Be(winner.Id);
  }

  [Fact]
  public async Task Given_OfferAlreadyClaimed_When_AddAsync_Then_PreCheckReturnsConflict()
  {
    // Arrange
    var offer = Offer(Guid.NewGuid());
    await using (var seed = NewContext())
    {
      (await new SqliteOfferClaimRepository(seed).AddAsync(Claim(offer))).IsSuccess.Should().BeTrue();
    }

    await using var context = NewContext();

    // Act
    var result = await new SqliteOfferClaimRepository(context).AddAsync(Claim(offer));

    // Assert
    result.Error!.Code.Should().Be("OfferClaimConflict");
    (await context.Set<OfferClaim>().CountAsync()).Should().Be(1);
  }

  [Fact]
  public async Task Given_TwoClaimsForSameOffer_When_InsertedBypassingTheRepository_Then_DatabaseRejectsTheSecond()
  {
    // Arrange
    var offer = Offer(Guid.NewGuid());
    await using var context = NewContext();
    context.Set<OfferClaim>().Add(Claim(offer));
    await context.SaveChangesAsync();
    context.Set<OfferClaim>().Add(Claim(offer));

    // Act
    var act = () => context.SaveChangesAsync();

    // Assert
    (await act.Should().ThrowAsync<DbUpdateException>())
      .Which.InnerException.Should().BeOfType<SqliteException>()
      .Which.SqliteErrorCode.Should().Be(19);
  }

  [Fact]
  public async Task Given_BrokenConnection_When_AddAsync_Then_ReturnsDatabaseErrorInsteadOfThrowing()
  {
    // Arrange: a context whose connection points at a database without the OfferClaims table.
    await using var empty = new SqliteConnection("Data Source=:memory:");
    await empty.OpenAsync();
    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>().UseSqlite(empty).Options;
    await using var context = new CampusCanteenDbContext(options);
    var claim = Claim(Offer(Guid.NewGuid()));

    // Act
    var result = await new SqliteOfferClaimRepository(context).AddAsync(claim);

    // Assert
    result.Error!.Code.Should().Be("DatabaseError");
  }

  [Fact]
  public async Task Given_StoredClaims_When_Querying_Then_FiltersByOrderStudentAndStatus()
  {
    // Arrange
    var first = Claim(Offer(Guid.NewGuid()));
    var second = Claim(Offer(Guid.NewGuid()));
    second.MarkPickedUp(Now);
    await using (var seed = NewContext())
    {
      seed.Set<OfferClaim>().AddRange(first, second);
      await seed.SaveChangesAsync();
    }

    await using var context = NewContext();
    var repository = new SqliteOfferClaimRepository(context);

    // Act + Assert
    (await repository.GetBySourceOrderIdsAsync([first.SourceOrderId])).Should().ContainSingle().Which.Id.Should().Be(first.Id);
    (await repository.GetByStudentIdAsync(second.ClaimedByStudentId)).Should().ContainSingle().Which.Id.Should().Be(second.Id);
    (await repository.GetByStatusAsync(OfferClaimStatus.Reserved)).Should().ContainSingle().Which.Id.Should().Be(first.Id);
    (await repository.GetByIdAsync(Guid.NewGuid())).Should().BeNull();
  }

  [Fact]
  public async Task Given_DetachedClaim_When_UpdateAsync_Then_PersistsAndBumpsVersion()
  {
    // Arrange
    var claim = Claim(Offer(Guid.NewGuid()));
    await using (var seed = NewContext())
    {
      seed.Set<OfferClaim>().Add(claim);
      await seed.SaveChangesAsync();
    }

    await using var context = NewContext();
    var loaded = await context.Set<OfferClaim>().AsNoTracking().SingleAsync();
    loaded.MarkPickedUp(Now);

    // Act
    var result = await new SqliteOfferClaimRepository(context).UpdateAsync(loaded);

    // Assert
    result.IsSuccess.Should().BeTrue();
    await using var verify = NewContext();
    var stored = await verify.Set<OfferClaim>().SingleAsync();
    stored.Status.Should().Be(OfferClaimStatus.PickedUp);
    stored.Version.Should().Be(1);
  }

  [Fact]
  public async Task Given_MissingClaim_When_UpdateAsync_Then_OfferClaimNotFound()
  {
    // Arrange
    await using var context = NewContext();

    // Act
    var result = await new SqliteOfferClaimRepository(context).UpdateAsync(Claim(Offer(Guid.NewGuid())));

    // Assert
    result.Error!.Code.Should().Be("OfferClaimNotFound");
  }

  [Fact]
  public async Task Given_StaleClaim_When_UpdateAsync_Then_ConflictMappedTo409()
  {
    // Arrange: two contexts load the same claim; the first saves (Version 0 -> 1).
    var claim = Claim(Offer(Guid.NewGuid()));
    await using (var seed = NewContext())
    {
      seed.Set<OfferClaim>().Add(claim);
      await seed.SaveChangesAsync();
    }

    await using var firstContext = NewContext();
    await using var staleContext = NewContext();
    var fresh = await firstContext.Set<OfferClaim>().SingleAsync();
    var stale = await staleContext.Set<OfferClaim>().SingleAsync();
    fresh.MarkPickedUp(Now);
    await new SqliteOfferClaimRepository(firstContext).UpdateAsync(fresh);
    stale.MarkPickedUp(Now.AddMinutes(1));

    // Act
    var result = await new SqliteOfferClaimRepository(staleContext).UpdateAsync(stale);

    // Assert
    result.Error!.Code.Should().Be("OfferClaimConflict");
    result.Error.GetKind().Should().Be(ErrorKind.Conflict);
  }

  [Fact]
  public async Task Given_BrokenConnection_When_UpdateAsync_Then_ReturnsDatabaseError()
  {
    // Arrange
    await using var empty = new SqliteConnection("Data Source=:memory:");
    await empty.OpenAsync();
    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>().UseSqlite(empty).Options;
    await using var context = new CampusCanteenDbContext(options);

    // Act
    var result = await new SqliteOfferClaimRepository(context).UpdateAsync(Claim(Offer(Guid.NewGuid())));

    // Assert
    result.Error!.Code.Should().Be("DatabaseError");
  }
}
