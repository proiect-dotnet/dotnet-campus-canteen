using System.Text.Json.Serialization;
using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;

public record StockNeedDto(
  [property: JsonConverter(typeof(JsonStringEnumConverter<Ingredient>))] Ingredient Ingredient,
  int Needed,
  int InStock,
  int Shortage);
