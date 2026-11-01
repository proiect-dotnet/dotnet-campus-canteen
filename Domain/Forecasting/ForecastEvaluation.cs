namespace dotnet_campus_canteen.Domain.Forecasting;

public record ForecastEvaluation(int HoldoutDays, double ModelMae, double BaselineMae);
