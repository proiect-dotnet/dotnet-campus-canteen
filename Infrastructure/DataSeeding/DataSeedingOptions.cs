namespace dotnet_campus_canteen.Infrastructure.DataSeeding;

// Operational service-hours policy for seeded pickup slots. Bound from the "DataSeeding"
// configuration section and flowed into the seeder via DataSeederOptions.
//
// The array properties default to EMPTY, not to the hard-coded hours: the .NET configuration
// binder APPENDS bound elements to a non-empty array default, which would double the values
// when the section is present in appsettings.json (and now also when the runtime overlay
// contributes them). The defaults live in <see cref="CreateDefault"/> for the rare path where
// no configuration is bound at all.
public class DataSeedingOptions
{
  public const string SectionName = "DataSeeding";

  /// <summary>Lunch-service hours used to generate seed pickup slots.</summary>
  public int[] LunchHours { get; set; } = [];

  /// <summary>Dinner-service hours used to generate seed pickup slots.</summary>
  public int[] DinnerHours { get; set; } = [];

  /// <summary>Minute offsets within each service hour used to generate seed pickup slots.</summary>
  public int[] SlotMinutes { get; set; } = [];

  /// <summary>The built-in defaults, used only when no configuration is bound.</summary>
  public static DataSeedingOptions CreateDefault() => new()
  {
    LunchHours = [11, 12, 13],
    DinnerHours = [17, 18],
    SlotMinutes = [0, 15, 30, 45],
  };
}
