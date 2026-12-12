using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.UnitTests.Features.Common;

/// <summary>
/// Pins the <see cref="ErrorExtensions.GetKind"/> mapping contract that the typed
/// persistence boundary (Wave 3) depends on: any error code ending in "Conflict" maps
/// to <see cref="ErrorKind.Conflict"/> (so a concurrent write becomes HTTP 409) and any
/// code ending in "NotFound" maps to <see cref="ErrorKind.NotFound"/> (HTTP 404),
/// regardless of the prefix the repository chose.
/// </summary>
public class ErrorKindMappingPropertyTests
{
  // Random non-empty prefixes made of plain letters, so the generated code is a realistic
  // repository code (e.g. "Order", "Stock") plus the suffix under test.
  private static Arbitrary<string> PrefixArb() =>
    Gen.Elements("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray())
      .NonEmptyListOf()
      .Select(chars => new string(chars.ToArray()))
      .ToArbitrary();

  [Property]
  public Property Code_ending_in_Conflict_maps_to_Conflict()
  {
    return Prop.ForAll(PrefixArb(), prefix =>
    {
      var error = new Error(prefix + "Conflict", "message");
      return error.GetKind() == ErrorKind.Conflict;
    });
  }

  [Property]
  public Property Code_ending_in_NotFound_maps_to_NotFound()
  {
    return Prop.ForAll(PrefixArb(), prefix =>
    {
      // Exclude the reserved "DatabaseError" short-circuit; a letters-only prefix plus
      // "NotFound" can never equal it, so every generated code exercises the suffix rule.
      var error = new Error(prefix + "NotFound", "message");
      return error.GetKind() == ErrorKind.NotFound;
    });
  }
}
