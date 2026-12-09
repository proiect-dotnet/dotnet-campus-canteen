using FsCheck.Xunit;

namespace dotnet_campus_canteen.UnitTests;

/// <summary>
/// Smoke test proving the FsCheck.Xunit property-based testing harness is wired in.
/// Real property tests live beside the code they cover (Domain, Infrastructure).
/// </summary>
public class FsCheckSmokeTests
{
  [Property]
  public bool Reversing_a_list_twice_yields_the_original(int[] xs)
  {
    var roundTrip = xs.Reverse().Reverse().ToArray();
    return roundTrip.SequenceEqual(xs);
  }
}
