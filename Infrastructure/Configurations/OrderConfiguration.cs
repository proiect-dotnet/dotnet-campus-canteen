using System.Text.Json;
using System.Text.Json.Serialization;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
  public void Configure(EntityTypeBuilder<Order> builder)
  {
    builder.ToTable("Orders");

    builder.HasKey(o => o.Id);
    builder.HasIndex(o => o.Id);
    builder.HasIndex(o => o.StudentId);
    builder.HasIndex(o => o.Status);

    builder.Ignore(o => o.Total);

    builder.Property(o => o.StudentId)
      .IsRequired();

    builder.Property(o => o.Status)
      .HasConversion<string>()
      .IsRequired();

    var jsonOptions = new JsonSerializerOptions
    {
      PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
      Converters =
      {
        new JsonStringEnumConverter(),
        new PickupWindowJsonConverter(),
        new OrderLineJsonConverter()
      }
    };

    builder.Property(o => o.PickupWindow)
      .HasConversion(
        pw => JsonSerializer.Serialize(pw, jsonOptions),
        json => JsonSerializer.Deserialize<PickupWindow>(json, jsonOptions)!)
      .HasColumnType("TEXT")
      .IsRequired();

    var lineListComparer = new ValueComparer<List<OrderLine>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
      c => c.ToList()
    );

    builder.Property<List<OrderLine>>("_lines")
      .HasConversion(
        v => JsonSerializer.Serialize(v, jsonOptions),
        json => (JsonSerializer.Deserialize<List<OrderLine>>(json, jsonOptions) ?? new List<OrderLine>())
      )
      .Metadata.SetValueComparer(lineListComparer);

    var asm = builder.Metadata.GetType().Assembly;
    var constructorBindingType = asm.GetType("Microsoft.EntityFrameworkCore.Metadata.ConstructorBinding")!;
    var propertyParameterBindingType = asm.GetType("Microsoft.EntityFrameworkCore.Metadata.PropertyParameterBinding")!;
    var parameterBindingType = asm.GetType("Microsoft.EntityFrameworkCore.Metadata.ParameterBinding")!;

    var ctor = typeof(Order).GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)[0];
    var idProp = builder.Metadata.FindProperty(nameof(Order.Id))!;
    var studentIdProp = builder.Metadata.FindProperty(nameof(Order.StudentId))!;
    var pwProp = builder.Metadata.FindProperty(nameof(Order.PickupWindow))!;
    var linesProp = builder.Metadata.FindProperty("_lines")!;

    var bId = Activator.CreateInstance(propertyParameterBindingType, idProp);
    var bStudentId = Activator.CreateInstance(propertyParameterBindingType, studentIdProp);
    var bPw = Activator.CreateInstance(propertyParameterBindingType, pwProp);
    var bLines = Activator.CreateInstance(propertyParameterBindingType, linesProp);

    var bindingsArray = Array.CreateInstance(parameterBindingType, 4);
    bindingsArray.SetValue(bId, 0);
    bindingsArray.SetValue(bStudentId, 1);
    bindingsArray.SetValue(bPw, 2);
    bindingsArray.SetValue(bLines, 3);

    var binding = Activator.CreateInstance(constructorBindingType, ctor, bindingsArray)!;

    var configSourceType = asm.GetType("Microsoft.EntityFrameworkCore.ConfigurationSource") ?? asm.GetType("Microsoft.EntityFrameworkCore.Metadata.ConfigurationSource")!;
    var explicitValue = Enum.Parse(configSourceType, "Explicit");

    var setBindingMethod = builder.Metadata.GetType().GetMethod("SetConstructorBinding", new[] { asm.GetType("Microsoft.EntityFrameworkCore.Metadata.InstantiationBinding")!, configSourceType });
    setBindingMethod!.Invoke(builder.Metadata, new object[] { binding, explicitValue });
  }
}

public class PickupWindowJsonConverter : JsonConverter<PickupWindow>
{
  public override PickupWindow? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    using var doc = JsonDocument.ParseValue(ref reader);
    var root = doc.RootElement;
    var start = root.GetProperty("start").GetDateTime();
    var end = root.GetProperty("end").GetDateTime();
    return PickupWindow.Create(start, end).Value;
  }

  public override void Write(Utf8JsonWriter writer, PickupWindow value, JsonSerializerOptions options)
  {
    writer.WriteStartObject();
    writer.WriteString("start", value.Start.ToString("o"));
    writer.WriteString("end", value.End.ToString("o"));
    writer.WriteEndObject();
  }
}

public class OrderLineJsonConverter : JsonConverter<OrderLine>
{
  public override OrderLine? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    using var doc = JsonDocument.ParseValue(ref reader);
    var root = doc.RootElement;
    var id = root.GetProperty("id").GetGuid();
    var menuItemId = root.GetProperty("menuItemId").GetGuid();
    var quantity = root.GetProperty("quantity").GetInt32();
    var priceElement = root.GetProperty("unitPrice");
    var val = priceElement.GetProperty("value").GetDecimal();
    var currencyStr = priceElement.GetProperty("currency").GetString();
    var currency = Enum.Parse<Currency>(currencyStr!, ignoreCase: true);
    var unitPrice = new Price(val, currency);

    List<Ingredient>? removedIngredients = null;
    if (root.TryGetProperty("removedIngredients", out var removedElem) && removedElem.ValueKind == JsonValueKind.Array)
    {
      removedIngredients = new List<Ingredient>();
      foreach (var item in removedElem.EnumerateArray())
      {
        if (Enum.TryParse<Ingredient>(item.GetString(), ignoreCase: true, out var ing))
        {
          removedIngredients.Add(ing);
        }
      }
    }

    return OrderLine.Create(id, menuItemId, quantity, unitPrice, removedIngredients).Value;
  }

  public override void Write(Utf8JsonWriter writer, OrderLine value, JsonSerializerOptions options)
  {
    writer.WriteStartObject();
    writer.WriteString("id", value.Id.ToString());
    writer.WriteString("menuItemId", value.MenuItemId.ToString());
    writer.WriteNumber("quantity", value.Quantity);
    writer.WriteStartObject("unitPrice");
    writer.WriteNumber("value", value.UnitPrice.Value);
    writer.WriteString("currency", value.UnitPrice.Currency.ToString());
    writer.WriteEndObject();
    writer.WriteStartArray("removedIngredients");
    foreach (var ing in value.RemovedIngredients)
    {
      writer.WriteStringValue(ing.ToString());
    }
    writer.WriteEndArray();
    writer.WriteEndObject();
  }
}
