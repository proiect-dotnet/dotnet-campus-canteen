using dotnet_campus_canteen.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class OrderFeedbackConfiguration : IEntityTypeConfiguration<OrderFeedback>
{
  public void Configure(EntityTypeBuilder<OrderFeedback> builder)
  {
    builder.ToTable("OrderFeedbacks");

    builder.HasKey(f => f.Id);

    builder.HasIndex(f => f.OrderId).IsUnique();
    builder.HasIndex(f => f.StudentId);
    builder.HasIndex(f => f.CreatedAt);

    builder.Property(f => f.OrderId).IsRequired();
    builder.Property(f => f.StudentId).IsRequired();
    builder.Property(f => f.Score).IsRequired();
    builder.Property(f => f.Comment).HasMaxLength(OrderFeedback.MaxCommentLength);
    builder.Property(f => f.CreatedAt).IsRequired();

    builder.HasOne<Order>()
      .WithMany()
      .HasForeignKey(f => f.OrderId)
      .OnDelete(DeleteBehavior.Cascade);
  }
}
