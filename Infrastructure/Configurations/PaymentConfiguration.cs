using dotnet_campus_canteen.Domain.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

// Picked up automatically by ApplyConfigurationsFromAssembly in CampusCanteenDbContext.
public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
  public void Configure(EntityTypeBuilder<Payment> builder)
  {
    builder.ToTable("Payments");

    builder.HasKey(p => p.Id);

    // One payment per order, looked up by OrderId (confirm/cancel flows). A real foreign key
    // ties the payment to its order and the unique index enforces the one-to-one relationship.
    builder.HasIndex(p => p.OrderId).IsUnique();
    builder.HasIndex(p => p.Status);
    builder.HasIndex(p => p.ProviderReference);

    builder.HasOne<dotnet_campus_canteen.Domain.Orders.Order>()
      .WithMany()
      .HasForeignKey(p => p.OrderId)
      .OnDelete(DeleteBehavior.Cascade);

    builder.Property(p => p.OrderId).IsRequired();

    builder.Property(p => p.Method)
      .HasConversion<string>()
      .IsRequired();

    builder.Property(p => p.AmountMinorUnits).IsRequired();

    builder.Property(p => p.Currency)
      .HasConversion<string>()
      .IsRequired();

    builder.Property(p => p.Status)
      .HasConversion<string>()
      .IsRequired();

    builder.Property(p => p.ProviderReference);

    builder.Property(p => p.CreatedAt).IsRequired();
    builder.Property(p => p.UpdatedAt).IsRequired();
  }
}
