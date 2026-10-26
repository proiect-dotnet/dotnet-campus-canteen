using System.Text.Json;
using System.Text.Json.Serialization;
using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
  public void Configure(EntityTypeBuilder<MenuItem> builder)
  {
    builder.ToTable("MenuItems");

    builder.HasKey(m => m.Id);
    builder.HasIndex(m => m.Id);
    builder.HasIndex(m => m.Name);

    var jsonOptions = new JsonSerializerOptions
    {
      PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
      Converters = { new JsonStringEnumConverter() }
    };

    builder.Property(m => m.Price)
      .HasConversion(
        price => JsonSerializer.Serialize(price, jsonOptions),
        json => JsonSerializer.Deserialize<Price>(json, jsonOptions)!)
      .HasColumnType("TEXT")
      .IsRequired();

    builder.Property(m => m.Name)
      .IsRequired()
      .HasMaxLength(200);

    builder.Property(m => m.Description)
      .HasMaxLength(1000);

    builder.Property(m => m.ImgUrl)
      .HasMaxLength(500);
  }
}
