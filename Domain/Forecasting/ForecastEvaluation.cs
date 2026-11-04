namespace dotnet_campus_canteen.Domain.Forecasting;

public record ForecastEvaluation(int HoldoutDays, double ModelMae, double BaselineMae)
{
  // A tie does not count as a win: the simpler rule is kept.
  public bool BeatsBaseline => ModelMae < BaselineMae;
}
