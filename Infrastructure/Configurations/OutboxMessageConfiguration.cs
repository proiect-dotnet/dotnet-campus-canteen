using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
  public void Configure(EntityTypeBuilder<OutboxMessage> builder)
  {
    builder.ToTable("OutboxMessages");

    builder.HasKey(m => m.Id);

    builder.Property(m => m.Type)
      .IsRequired();

    builder.Property(m => m.Payload)
      .IsRequired();

    builder.Property(m => m.OccurredAt)
      .IsRequired();

    builder.Property(m => m.ProcessedAt);
    builder.Property(m => m.Attempts);
    builder.Property(m => m.LastError);
    builder.Property(m => m.NextAttemptAt);

    // The relay's "unprocessed and due" query filters on ProcessedAt == null and a
    // NextAttemptAt gate, so a composite index over both keeps that scan cheap.
    builder.HasIndex(m => new { m.ProcessedAt, m.NextAttemptAt });
  }
}
