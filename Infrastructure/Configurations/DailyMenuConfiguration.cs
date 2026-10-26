using System.Text.Json;
using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class DailyMenuConfiguration : IEntityTypeConfiguration<DailyMenu>
{
  public void Configure(EntityTypeBuilder<DailyMenu> builder)
  {
    builder.ToTable("DailyMenus");

    builder.HasKey(d => d.Id);
    builder.HasIndex(d => d.Id);
    builder.HasIndex(d => d.MenuDate);

    builder.Property(d => d.MenuDate)
      .IsRequired();

    var guidListComparer = new ValueComparer<IReadOnlyList<Guid>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
      c => c.ToList().AsReadOnly()
    );

    builder.Property(d => d.MenuItemIds)
      .HasField("_menuItemIds")
      .UsePropertyAccessMode(PropertyAccessMode.Field)
      .HasConversion(
        v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
        v => JsonSerializer.Deserialize<List<Guid>>(v, (JsonSerializerOptions?)null) ?? new List<Guid>()
      )
      .Metadata.SetValueComparer(guidListComparer);
  }
}
