namespace dotnet_campus_canteen.Domain.Forecasting;

public record ForecastEvaluationReport(ForecastEvaluation? Total, IReadOnlyList<MenuItemEvaluation> MenuItems);
