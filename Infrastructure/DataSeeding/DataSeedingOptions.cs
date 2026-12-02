namespace dotnet_campus_canteen.Infrastructure.DataSeeding;

// Operational service-hours policy for seeded pickup slots. Bound from the "DataSeeding"
// configuration section and flowed into the seeder via DataSeederOptions.
public class DataSeedingOptions
{
  public const string SectionName = "DataSeeding";

  /// <summary>Lunch-service hours used to generate seed pickup slots.</summary>
  public int[] LunchHours { get; set; } = [11, 12, 13];

  /// <summary>Dinner-service hours used to generate seed pickup slots.</summary>
  public int[] DinnerHours { get; set; } = [17, 18];

  /// <summary>Minute offsets within each service hour used to generate seed pickup slots.</summary>
  public int[] SlotMinutes { get; set; } = [0, 15, 30, 45];
}
