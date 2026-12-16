using dotnet_campus_canteen.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
{
  public void Configure(EntityTypeBuilder<AppSetting> builder)
  {
    builder.ToTable("AppSettings");

    builder.HasKey(s => s.Key);

    builder.Property(s => s.Key)
      .IsRequired();

    builder.Property(s => s.Value)
      .IsRequired();

    builder.Property(s => s.UpdatedAt)
      .IsRequired();
  }
}
