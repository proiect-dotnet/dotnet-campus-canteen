namespace dotnet_campus_canteen.Infrastructure.Forecasting;

public class DemandForecastOutput
{
  public float[] Forecast { get; set; } = [];
  public float[] LowerBound { get; set; } = [];
  public float[] UpperBound { get; set; } = [];
}
