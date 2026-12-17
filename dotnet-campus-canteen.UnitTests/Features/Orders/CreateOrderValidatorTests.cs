using dotnet_campus_canteen.Features.Orders.CreateOrder;
using FluentAssertions;
using FluentValidation.TestHelper;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class CreateOrderValidatorTests
{
  private readonly CreateOrderValidator _validator = new();

  private static CreateOrderCommand Valid() => new(
    StudentId: Guid.NewGuid(),
    PickupWindow: new CreateOrderPickupWindowRequest(
      new DateTime(2026, 6, 15, 12, 0, 0), new DateTime(2026, 6, 15, 12, 15, 0)),
    Start: null, End: null,
    Lines: new[] { new CreateOrderLineRequest(Guid.NewGuid(), 1) });

  [Fact]
  public void Given_ValidCommand_When_Validating_Then_Passes()
  {
    _validator.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();
  }

  [Fact]
  public void Given_NoLines_When_Validating_Then_Fails()
  {
    var cmd = Valid() with { Lines = Array.Empty<CreateOrderLineRequest>() };
    _validator.TestValidate(cmd).ShouldHaveValidationErrorFor(c => c.Lines);
  }

  [Fact]
  public void Given_NullLines_When_Validating_Then_Fails()
  {
    var cmd = Valid() with { Lines = null };
    _validator.TestValidate(cmd).ShouldHaveValidationErrorFor(c => c.Lines);
  }

  [Fact]
  public void Given_ZeroQuantity_When_Validating_Then_Fails()
  {
    var cmd = Valid() with { Lines = new[] { new CreateOrderLineRequest(Guid.NewGuid(), 0) } };
    _validator.TestValidate(cmd).ShouldHaveValidationErrorFor("Lines[0].Quantity");
  }

  [Fact]
  public void Given_NegativeQuantity_When_Validating_Then_Fails()
  {
    var cmd = Valid() with { Lines = new[] { new CreateOrderLineRequest(Guid.NewGuid(), -3) } };
    _validator.TestValidate(cmd).ShouldHaveValidationErrorFor("Lines[0].Quantity");
  }

  [Fact]
  public void Given_EmptyMenuItemId_When_Validating_Then_Fails()
  {
    var cmd = Valid() with { Lines = new[] { new CreateOrderLineRequest(Guid.Empty, 1) } };
    _validator.TestValidate(cmd).ShouldHaveValidationErrorFor("Lines[0].MenuItemId");
  }

  [Fact]
  public void Given_NoPickupWindowAtAll_When_Validating_Then_Fails()
  {
    var cmd = Valid() with { PickupWindow = null, Start = null, End = null };
    _validator.TestValidate(cmd).ShouldHaveValidationErrorFor("pickupWindow");
  }

  [Fact]
  public void Given_LooseStartEnd_When_Validating_Then_Passes()
  {
    // A window supplied via the loose Start/End pair (no PickupWindow object) is well-formed input.
    var cmd = Valid() with
    {
      PickupWindow = null,
      Start = new DateTime(2026, 6, 15, 12, 0, 0),
      End = new DateTime(2026, 6, 15, 12, 15, 0),
    };
    _validator.TestValidate(cmd).ShouldNotHaveAnyValidationErrors();
  }

  [Fact]
  public void Given_TooManyLines_When_Validating_Then_Fails()
  {
    var lines = Enumerable.Range(0, CreateOrderValidator.MaxLines + 1)
      .Select(_ => new CreateOrderLineRequest(Guid.NewGuid(), 1)).ToArray();
    var cmd = Valid() with { Lines = lines };
    _validator.TestValidate(cmd).ShouldHaveValidationErrorFor(c => c.Lines);
  }

  // The validator must NOT re-check the start<end business relation; an inverted window with
  // otherwise valid shape passes input validation (the domain's PickupWindow.Create rejects it).
  [Fact]
  public void Given_InvertedWindowButValidShape_When_Validating_Then_Passes()
  {
    var cmd = Valid() with
    {
      PickupWindow = new CreateOrderPickupWindowRequest(
        new DateTime(2026, 6, 15, 12, 15, 0), new DateTime(2026, 6, 15, 12, 0, 0)),
    };
    _validator.TestValidate(cmd).ShouldNotHaveAnyValidationErrors();
  }
}
