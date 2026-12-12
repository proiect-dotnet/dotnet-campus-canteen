using System.Text.Json.Serialization;

namespace dotnet_campus_canteen.Domain.Ingredients;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Ingredient
{
  Potato,
  Bread,
  Ketchup,
  Mayo,
  Chicken,
  Cheese,
  Lettuce,
  Tomato,
  Bun,
  BeefPatty,
  Egg,
  Rice
}
