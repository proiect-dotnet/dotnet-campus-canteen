using dotnet_campus_canteen.Domain.Loyalty;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

// Picked up automatically by ApplyConfigurationsFromAssembly in CampusCanteenDbContext.
public class LoyaltyTransactionConfiguration : IEntityTypeConfiguration<LoyaltyTransaction>
{
  public void Configure(EntityTypeBuilder<LoyaltyTransaction> builder)
  {
    builder.ToTable("LoyaltyTransactions");

    builder.HasKey(t => t.Id);

    builder.Property(t => t.StudentId).IsRequired();
    builder.Property(t => t.ReferenceType).IsRequired();
    builder.Property(t => t.ReferenceId).IsRequired();
    builder.Property(t => t.TransactionType).HasConversion<string>().IsRequired();
    builder.Property(t => t.PointsDelta).IsRequired();
    builder.Property(t => t.Description);
    builder.Property(t => t.CreatedAtUtc).IsRequired();

    // Student-scoped ledger reads (GET /api/v2/me/loyalty) filter and order by this.
    builder.HasIndex(t => t.StudentId);

    // Idempotency guard: at most one entry per (cause, kind). A duplicated pickup/cancel/noshow
    // event or a handler retry that re-posts the same credit/debit fails the INSERT here, so
    // points are never double-awarded or double-refunded. SQLite surfaces this as error 19
    // (SQLITE_CONSTRAINT), which SqliteLoyaltyRepository maps to LoyaltyTransactionConflict.
    builder.HasIndex(t => new { t.ReferenceType, t.ReferenceId, t.TransactionType }).IsUnique();
  }
}
