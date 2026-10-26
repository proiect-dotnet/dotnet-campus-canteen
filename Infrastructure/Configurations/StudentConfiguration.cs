using System.Text.Json;
using dotnet_campus_canteen.Domain.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class StudentConfiguration : IEntityTypeConfiguration<Student>
{
  public void Configure(EntityTypeBuilder<Student> builder)
  {
    builder.ToTable("Students");

    builder.HasKey(s => s.Id);
    builder.HasIndex(s => s.Id);
    builder.HasIndex(s => s.PhoneNumber);
    builder.HasIndex(s => s.LastName);

    builder.Property(s => s.FirstName)
      .IsRequired()
      .HasMaxLength(100);

    builder.Property(s => s.LastName)
      .IsRequired()
      .HasMaxLength(100);

    builder.Property(s => s.PhoneNumber)
      .IsRequired()
      .HasMaxLength(30);

    var guidListComparer = new ValueComparer<IReadOnlyList<Guid>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
      c => c.ToList().AsReadOnly()
    );

    builder.Property(s => s.OrderHistory)
      .HasField("_orderHistory")
      .UsePropertyAccessMode(PropertyAccessMode.Field)
      .HasConversion(
        v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
        v => JsonSerializer.Deserialize<List<Guid>>(v, (JsonSerializerOptions?)null) ?? new List<Guid>()
      )
      .Metadata.SetValueComparer(guidListComparer);
  }
}
