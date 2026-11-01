using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

public static class SyntheticOrderHistoryGenerator
{
  public const int DefaultDays = 120;
  public const int DefaultSeed = 42;
  
  private static readonly double[] WeekdayLevels = [20, 115, 120, 125, 118, 100, 35];
  private const double TrendPerDay = 0.15;
  private const double NoiseStdDev = 6.0;

  public static IReadOnlyList<DailyOrderCount> Generate(DateOnly lastDay, int days = DefaultDays, int seed = DefaultSeed)
  {
    if (days <= 0)
    {
      throw new ArgumentOutOfRangeException(nameof(days), "Days must be positive.");
    }

    var random = new Random(seed);
    var firstDay = lastDay.AddDays(-(days - 1));
    var history = new List<DailyOrderCount>(days);
    for (int i = 0; i < days; i++)
    {
      var date = firstDay.AddDays(i);
      var value = WeekdayLevels[(int)date.DayOfWeek] + TrendPerDay * i + NoiseStdDev * NextGaussian(random);
      history.Add(new DailyOrderCount(date, Math.Max(0, (int)Math.Round(value))));
    }

    return history;
  }
  
  private static double NextGaussian(Random random)
  {
    var u1 = 1.0 - random.NextDouble();
    var u2 = random.NextDouble();
    return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
  }
}
