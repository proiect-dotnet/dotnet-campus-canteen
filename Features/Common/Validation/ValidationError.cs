using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Features.Common.Validation;

/// <summary>
/// Builds the <see cref="Error"/> returned when input validation fails. The code is
/// "ValidationFailed", which <see cref="ErrorExtensions.GetKind"/> classifies as
/// <see cref="ErrorKind.Validation"/> → HTTP 400, so an invalid request never reaches
/// the handler and never returns a 500.
/// </summary>
public static class ValidationError
{
  public const string Code = "ValidationFailed";

  /// <summary>
  /// One line per failed rule, as "PropertyName: message", joined so the client sees
  /// every problem at once. FluentValidation already de-duplicates per rule.
  /// </summary>
  public static Error FromFailures(IEnumerable<string> messages) =>
    new(Code, string.Join(" | ", messages));
}
