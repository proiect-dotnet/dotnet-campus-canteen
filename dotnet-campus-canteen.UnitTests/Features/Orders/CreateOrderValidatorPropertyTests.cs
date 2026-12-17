using dotnet_campus_canteen.Features.Orders.CreateOrder;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.Tests.Features.Orders;

/// <summary>
/// Property-based checks on the INPUT-SHAPE rules of <see cref="CreateOrderValidator"/>.
/// These assert the shape contract holds for whole ranges of inputs, not single cases.
/// </summary>
public sealed class CreateOrderValidatorPropertyTests
{
  private static readonly CreateOrderValidator Validator = new();

  private static CreateOrderCommand WithLines(params CreateOrderLineRequest[] lines) => new(
    StudentId: Guid.NewGuid(),
    PickupWindow: new CreateOrderPickupWindowRequest(
      new DateTime(2026, 6, 15, 12, 0, 0), new DateTime(2026, 6, 15, 12, 15, 0)),
    Start: null, End: null,
    Lines: lines);

  // Generator for a non-positive quantity (0 or negative).
  private static Arbitrary<int> NonPositive() =>
    Gen.Choose(-10000, 0).ToArbitrary();

  // Generator for a positive quantity.
  private static Arbitrary<int> Positive() =>
    Gen.Choose(1, 10000).ToArbitrary();

  [Property]
  public Property Any_nonpositive_quantity_is_rejected()
  {
    return Prop.ForAll(NonPositive(), qty =>
    {
      var cmd = WithLines(new CreateOrderLineRequest(Guid.NewGuid(), qty));
      return !Validator.Validate(cmd).IsValid;
    });
  }

  [Property]
  public Property Any_positive_quantity_with_valid_shape_is_accepted()
  {
    return Prop.ForAll(Positive(), qty =>
    {
      var cmd = WithLines(new CreateOrderLineRequest(Guid.NewGuid(), qty));
      return Validator.Validate(cmd).IsValid;
    });
  }

  [Property]
  public Property An_empty_menu_item_id_is_always_rejected()
  {
    return Prop.ForAll(Positive(), qty =>
    {
      var cmd = WithLines(new CreateOrderLineRequest(Guid.Empty, qty));
      return !Validator.Validate(cmd).IsValid;
    });
  }

  // A line count within [1, MaxLines] of well-formed lines is always accepted;
  // more than MaxLines is always rejected.
  [Property]
  public Property Line_count_boundary_is_respected()
  {
    return Prop.ForAll(Gen.Choose(1, CreateOrderValidator.MaxLines * 2).ToArbitrary(), count =>
    {
      var lines = Enumerable.Range(0, count)
        .Select(_ => new CreateOrderLineRequest(Guid.NewGuid(), 1)).ToArray();
      var cmd = WithLines(lines);
      var valid = Validator.Validate(cmd).IsValid;
      return valid == (count <= CreateOrderValidator.MaxLines);
    });
  }
}
