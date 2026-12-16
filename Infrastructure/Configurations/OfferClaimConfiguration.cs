using dotnet_campus_canteen.Domain.Offers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

// Picked up automatically by ApplyConfigurationsFromAssembly in CampusCanteenDbContext.
public class OfferClaimConfiguration : IEntityTypeConfiguration<OfferClaim>
{
  public void Configure(EntityTypeBuilder<OfferClaim> builder)
  {
    builder.ToTable("OfferClaims");

    builder.HasKey(c => c.Id);

    // One offer (= one source order line) can be claimed at most once. This is the guarantee
    // against two students taking the same offer at the same time: the second INSERT fails.
    builder.HasIndex(c => c.SourceLineId).IsUnique();
    builder.HasIndex(c => c.SourceOrderId);
    builder.HasIndex(c => c.ClaimedByStudentId);
    builder.HasIndex(c => c.Status);

    builder.Property(c => c.SourceOrderId).IsRequired();
    builder.Property(c => c.SourceLineId).IsRequired();
    builder.Property(c => c.MenuItemId).IsRequired();
    builder.Property(c => c.ClaimedByStudentId).IsRequired();
    // Links the claim to the real Order created for the student. Claiming now creates an order
    // (the claim row is the atomic one-per-offer dedup record) rather than a stand-alone reservation.
    builder.Property(c => c.OrderId).IsRequired();
    builder.HasIndex(c => c.OrderId);
    builder.Property(c => c.Currency).HasConversion<string>().IsRequired();
    builder.Property(c => c.Status).HasConversion<string>().IsRequired();

    // Same optimistic-concurrency scheme as Order/StockItem: bumped in SaveChangesAsync.
    builder.Property(c => c.Version).IsConcurrencyToken();
  }
}
