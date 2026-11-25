namespace dotnet_campus_canteen.Infrastructure.ReadyTimes;

public static class SyntheticPreparationTimeGenerator
{
  public const int DefaultCount = 2000;
  public const int DefaultSeed = 42;

  private const double BaseMinutes = 3.0;
  private const double MinutesPerItem = 1.2;
  private const double MinutesPerIngredient = 0.5;
  private const double MinutesPerQueuedOrder = 0.9;
  private const double RushHourMinutes = 3.0;
  private const double NoiseStdDev = 1.5;

  // Lunch rush is modeled as the noon and 1pm hours; rush hours add RushHourMinutes to prep time.
  public static bool IsRushHour(int hourOfDay) => hourOfDay is 12 or 13;

  public static IReadOnlyList<PreparationTimeSample> Generate(int count = DefaultCount, int seed = DefaultSeed)
  {
    if (count <= 0)
    {
      throw new ArgumentOutOfRangeException(nameof(count), "Count must be positive.");
    }

    var random = new Random(seed);
    var samples = new List<PreparationTimeSample>(count);
    for (int i = 0; i < count; i++)
    {
      // Synthetic order shape: 1-6 items, each with 1-4 ingredients, a 0-15 order queue,
      // and a serving hour from 10:00 to 15:00 (upper bounds exclusive in Random.Next).
      int items = random.Next(1, 7);
      int ingredients = 0;
      for (int item = 0; item < items; item++)
      {
        ingredients += random.Next(1, 5);
      }

      int queue = random.Next(0, 16);
      int hour = random.Next(10, 16);
      bool rush = IsRushHour(hour);

      double minutes = BaseMinutes
                       + MinutesPerItem * items
                       + MinutesPerIngredient * ingredients
                       + MinutesPerQueuedOrder * queue
                       + (rush ? RushHourMinutes : 0)
                       + NoiseStdDev * NextGaussian(random);

      samples.Add(new PreparationTimeSample
      {
        ItemCount = items,
        IngredientCount = ingredients,
        OrdersInQueue = queue,
        HourOfDay = hour,
        IsRushHour = rush ? 1f : 0f,
        Label = (float)Math.Max(1.0, minutes)
      });
    }

    return samples;
  }

  private static double NextGaussian(Random random)
  {
    var u1 = 1.0 - random.NextDouble();
    var u2 = random.NextDouble();
    return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
  }
}
