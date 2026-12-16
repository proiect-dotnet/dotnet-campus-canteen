using dotnet_campus_canteen.Domain.Loyalty;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

// Picked up automatically by ApplyConfigurationsFromAssembly in CampusCanteenDbContext.
public class LoyaltyAccountConfiguration : IEntityTypeConfiguration<LoyaltyAccount>
{
  public void Configure(EntityTypeBuilder<LoyaltyAccount> builder)
  {
    builder.ToTable("LoyaltyAccounts");

    // One account per student: StudentId is the primary key (1:1 with Student).
    builder.HasKey(a => a.StudentId);

    builder.Property(a => a.PointsBalance).IsRequired();
    builder.Property(a => a.LifetimeEarnedPoints).IsRequired();
    builder.Property(a => a.MultiplierResetActive).IsRequired();

    // Same optimistic-concurrency scheme as Order/StockItem/OfferClaim: the int is bumped in
    // CampusCanteenDbContext.BumpConcurrencyTokens on every modification, so two concurrent
    // redemptions against the same balance cannot both win — the loser gets a
    // DbUpdateConcurrencyException and the unit of work retries or fails with ConcurrencyConflict.
    builder.Property(a => a.Version).IsConcurrencyToken();
  }
}
