namespace dotnet_campus_canteen.Domain.Forecasting;

// Evaluation is null when the history is too short for a holdout test (cold start).
public record MenuItemEvaluation(Guid MenuItemId, ForecastEvaluation? Evaluation)
{
  // The model is used only when it was shown to beat the baseline on held-out days.
  public string Method => Evaluation?.BeatsBaseline == true ? ForecastMethod.Ssa : ForecastMethod.Baseline;
}
