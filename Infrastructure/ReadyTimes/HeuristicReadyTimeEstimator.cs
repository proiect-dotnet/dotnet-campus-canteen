using dotnet_campus_canteen.Domain.ReadyTimes;

namespace dotnet_campus_canteen.Infrastructure.ReadyTimes;

/// <summary>
/// Non-ML ready-time estimator used as a fallback when the ML.NET model cannot run
/// (for example when native MKL/OpenMP libraries fail to load). It applies a transparent
/// linear formula over the same features the model uses, with coefficients matched to
/// <see cref="SyntheticPreparationTimeGenerator"/> so its estimates land on the same
/// scale as the data the model was trained on. It never trains, loads native code, or
/// throws for valid input.
/// </summary>
public sealed class HeuristicReadyTimeEstimator : IReadyTimeEstimator
{
  // Coefficients mirror SyntheticPreparationTimeGenerator so the heuristic and the model
  // agree on magnitude; the heuristic is simply the generator's mean (noise dropped).
  public const double BaseMinutes = 3.0;
  public const double MinutesPerItem = 1.2;
  public const double MinutesPerIngredient = 0.5;
  public const double MinutesPerQueuedOrder = 0.9;
  public const double RushHourMinutes = 3.0;

  /// <summary>Floor on any estimate, matching the SDCA estimator's <c>MinimumMinutes</c>.</summary>
  public const double MinimumMinutes = 1.0;

  /// <summary>
  /// Fixed half-width of the predicted interval, in minutes. Chosen to match the synthetic
  /// generator's noise standard deviation (1.5) so the interval reflects the same spread
  /// the model's held-out MAE captures.
  /// </summary>
  public const double IntervalMarginMinutes = 1.5;

  public ReadyTimeEstimate Estimate(ReadyTimeInput input)
  {
    ArgumentNullException.ThrowIfNull(input);

    var items = Math.Max(0, input.ItemCount);
    var ingredients = Math.Max(0, input.IngredientCount);
    var queue = Math.Max(0, input.OrdersInQueue);

    var predicted = BaseMinutes
                    + MinutesPerItem * items
                    + MinutesPerIngredient * ingredients
                    + MinutesPerQueuedOrder * queue
                    + (SyntheticPreparationTimeGenerator.IsRushHour(input.HourOfDay) ? RushHourMinutes : 0);

    predicted = Math.Max(MinimumMinutes, predicted);

    var from = Math.Max(MinimumMinutes, predicted - IntervalMarginMinutes);
    var to = predicted + IntervalMarginMinutes;
    return new ReadyTimeEstimate(Math.Round(from, 1), Math.Round(to, 1));
  }
}
