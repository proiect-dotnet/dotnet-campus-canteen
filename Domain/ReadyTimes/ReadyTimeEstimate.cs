namespace dotnet_campus_canteen.Domain.ReadyTimes;

// estimated preparation interval in minutes from the moment the kitchen confirms the order
public record ReadyTimeEstimate(double FromMinutes, double ToMinutes);
