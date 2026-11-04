namespace dotnet_campus_canteen.Domain.ReadyTimes;

public interface IReadyTimeEstimator
{
  ReadyTimeEstimate Estimate(ReadyTimeInput input);
}
