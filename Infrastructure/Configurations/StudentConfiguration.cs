using System.Text.Json;
using System.Text.Json.Serialization;
using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Infrastructure.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class StudentConfiguration : IEntityTypeConfiguration<Student>
{
  private readonly IEncryptionService _encryptionService;

  public StudentConfiguration(IEncryptionService encryptionService)
  {
    _encryptionService = encryptionService;
  }

  public void Configure(EntityTypeBuilder<Student> builder)
  {
    builder.ToTable("Students");

    builder.HasKey(s => s.Id);
    builder.HasIndex(s => s.Id);
    builder.HasIndex(s => s.LastName);

    builder.Property(s => s.FirstName)
      .IsRequired()
      .HasMaxLength(100);

    builder.Property(s => s.LastName)
      .IsRequired()
      .HasMaxLength(100);

    var phoneConverter = new ValueConverter<string, string>(
      v => _encryptionService.Encrypt(v),
      v => _encryptionService.Decrypt(v)
    );

    builder.Property(s => s.PhoneNumber)
      .IsRequired()
      .HasMaxLength(256)
      .HasColumnType("TEXT")
      .HasConversion(phoneConverter);

    builder.Property<string>("PhoneNumberHash")
      .HasMaxLength(64)
      .IsRequired();

    builder.HasIndex("PhoneNumberHash");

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

    var jsonOptions = new JsonSerializerOptions
    {
      PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
      Converters = { new JsonStringEnumConverter() }
    };

    var allergiesComparer = new ValueComparer<IReadOnlyCollection<Allergen>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
      c => c.ToList().AsReadOnly()
    );

    builder.Property(s => s.Allergies)
      .HasField("_allergies")
      .UsePropertyAccessMode(PropertyAccessMode.Field)
      .HasConversion(
        v => JsonSerializer.Serialize(v, jsonOptions),
        v => JsonSerializer.Deserialize<List<Allergen>>(v, jsonOptions) ?? new List<Allergen>()
      )
      .HasColumnType("TEXT")
      .Metadata.SetValueComparer(allergiesComparer);

    var customAllergiesComparer = new ValueComparer<IReadOnlyCollection<string>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, StringComparer.Ordinal.GetHashCode(v))),
      c => c.ToList().AsReadOnly()
    );

    builder.Property(s => s.CustomAllergies)
      .HasField("_customAllergies")
      .UsePropertyAccessMode(PropertyAccessMode.Field)
      .HasConversion(
        v => JsonSerializer.Serialize(v, jsonOptions),
        v => string.IsNullOrWhiteSpace(v)
          ? new List<string>()
          : JsonSerializer.Deserialize<List<string>>(v, jsonOptions) ?? new List<string>()
      )
      .HasColumnType("TEXT")
      .HasDefaultValueSql("'[]'")
      .Metadata.SetValueComparer(customAllergiesComparer);
  }
}
