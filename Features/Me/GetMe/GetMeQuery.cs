namespace dotnet_campus_canteen.Features.Me.GetMe;

public record GetMeQuery(string UserId, string? Username, string? FirstName, string? LastName, IReadOnlyList<string> Roles);
