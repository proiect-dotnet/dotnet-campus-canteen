namespace dotnet_campus_canteen.Features.Me.GetMe;

public record GetMeResponse(
    string UserId,
    string? Username,
    string? FirstName,
    string? LastName,
    IReadOnlyList<string> Roles,
    MeStudentDto? Student);
