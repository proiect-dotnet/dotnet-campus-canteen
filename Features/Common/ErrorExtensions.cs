using dotnet_campus_canteen.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Common;

public static class ErrorExtensions
{
  public static ErrorKind GetKind(this Error error)
  {
    if (error.Code == "DatabaseError")
    {
      return ErrorKind.Internal;
    }

    if (error.Code.EndsWith("NotFound", StringComparison.Ordinal))
    {
      return ErrorKind.NotFound;
    }

    if (error.Code.EndsWith("AlreadyExists", StringComparison.Ordinal)
        || error.Code.EndsWith("Conflict", StringComparison.Ordinal)
        || error.Code.StartsWith("Duplicate", StringComparison.Ordinal))
    {
      return ErrorKind.Conflict;
    }

    return ErrorKind.Validation;
  }

  public static Results<TSuccess, BadRequest<string>, NotFound<string>, Conflict<string>> ToHttpResult<TSuccess>(this Error error)
    where TSuccess : IResult
  {
    return error.GetKind() switch
    {
      ErrorKind.NotFound => TypedResults.NotFound(error.Message),
      ErrorKind.Conflict => TypedResults.Conflict(error.Message),
      ErrorKind.Internal => throw new InvalidOperationException($"Persistence failure ({error.Code}): {error.Message}"),
      _ => TypedResults.BadRequest(error.Message)
    };
  }
}
