using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

// SYNTHETIC DATA: real per-product sales history does not exist yet. Every number here is generated
// from a fixed seed so results are deterministic, and none of it reflects real canteen sales.
public static class SyntheticOrderHistoryGenerator
{
  public const int DefaultDays = 120;
  public const int DefaultSeed = 42;

  private static readonly double[] WeekdayLevels = [20, 115, 120, 125, 118, 100, 35];
  private const double TrendPerDay = 0.15;
  private const double NoiseStdDev = 6.0;

  private const int PatternCount = 3;
  private const double FridayFactor = 2.5;
  private const double GrowthPerDay = 0.01;
  private const double ShareNoiseStdDev = 0.15;

  // Per-product base popularity multiplier drawn uniformly from [PopularityBase, PopularityBase + PopularitySpan).
  private const double PopularityBase = 0.7;
  private const double PopularitySpan = 0.6;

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

  // Each day's total from Generate is split between the products, so the products always add up to that total
  // and inherit its weekly shape. The patterns go to products in Id order: Friday peak, slow upward trend, flat.
  public static IReadOnlyList<MenuItemSalesHistory> GenerateByMenuItem(IReadOnlyCollection<Guid> menuItemIds, DateOnly lastDay, int days = DefaultDays, int seed = DefaultSeed)
  {
    var totals = Generate(lastDay, days, seed);
    var ids = menuItemIds.Distinct().Order().ToList();
    var randoms = ids.Select((_, item) => new Random(seed + 1 + item)).ToList();
    var popularity = randoms.Select(r => PopularityBase + PopularitySpan * r.NextDouble()).ToList();
    var series = ids.Select(_ => new List<DailyOrderCount>(days)).ToList();

    for (int day = 0; day < days; day++)
    {
      var date = totals[day].Date;
      var currentDay = day;
      var weights = ids
        .Select((_, item) => popularity[item] * PatternFactor(item, date, currentDay) * Math.Exp(ShareNoiseStdDev * NextGaussian(randoms[item])))
        .ToList();

      var portions = SplitExactly(totals[day].Orders, weights);
      for (int item = 0; item < ids.Count; item++)
      {
        series[item].Add(new DailyOrderCount(date, portions[item]));
      }
    }

    return ids.Select((id, item) => new MenuItemSalesHistory(id, series[item])).ToList();
  }

  private static double PatternFactor(int item, DateOnly date, int day)
  {
    return (item % PatternCount) switch
    {
      0 => date.DayOfWeek == DayOfWeek.Friday ? FridayFactor : 1.0,
      1 => 1.0 + GrowthPerDay * day,
      _ => 1.0
    };
  }

  // Largest remainder method: whole, non-negative portions whose sum is exactly the total.
  private static int[] SplitExactly(int total, IReadOnlyList<double> weights)
  {
    var weightSum = weights.Sum();
    var exact = weights.Select(w => total * w / weightSum).ToList();
    var portions = exact.Select(e => (int)Math.Floor(e)).ToArray();
    var left = total - portions.Sum();

    var largestRemainders = Enumerable.Range(0, exact.Count)
      .OrderByDescending(i => exact[i] - portions[i])
      .ThenBy(i => i)
      .Take(left);

    foreach (var item in largestRemainders)
    {
      portions[item]++;
    }

    return portions;
  }

  private static double NextGaussian(Random random)
  {
    var u1 = 1.0 - random.NextDouble();
    var u2 = random.NextDouble();
    return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
  }
}
