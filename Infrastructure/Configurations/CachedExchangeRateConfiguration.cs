using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class CachedExchangeRateConfiguration : IEntityTypeConfiguration<CachedExchangeRate>
{
  public void Configure(EntityTypeBuilder<CachedExchangeRate> builder)
  {
    builder.ToTable("CachedExchangeRates");

    builder.HasKey(r => r.Id);

    builder.Property(r => r.Base)
      .IsRequired();

    builder.Property(r => r.Quote)
      .IsRequired();

    // Store the decimal as TEXT to keep the exact value (SQLite has no native decimal),
    // matching how MenuItem/Order money amounts are persisted in this codebase.
    builder.Property(r => r.RatePerBaseUnit)
      .HasColumnType("TEXT")
      .IsRequired();

    builder.Property(r => r.FetchedAt)
      .IsRequired();

    // One logical row per currency pair: the poller upserts by (Base, Quote).
    builder.HasIndex(r => new { r.Base, r.Quote })
      .IsUnique();
  }
}
