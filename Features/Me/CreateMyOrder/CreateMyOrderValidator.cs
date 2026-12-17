using dotnet_campus_canteen.Features.Orders.CreateOrder;
using FluentValidation;

namespace dotnet_campus_canteen.Features.Me.CreateMyOrder;

/// <summary>
/// INPUT-SHAPE validation for a student placing their own order. Mirrors
/// <see cref="CreateOrderValidator"/>: a pickup window must be supplied (object OR
/// Start/End), at least one line, each line well-formed. Business rules (stock, cutoff,
/// eligibility, allergens) and the exact start&lt;end relation stay in the handler/domain.
/// </summary>
public sealed class CreateMyOrderValidator : AbstractValidator<CreateMyOrderCommand>
{
  public CreateMyOrderValidator()
  {
    RuleFor(c => c)
      .Must(c => c.PickupWindow is not null || (c.Start.HasValue && c.End.HasValue))
      .WithName("pickupWindow")
      .WithMessage("A pickup window is required: provide PickupWindow or both Start and End.");
    // Note: the window-present predicate mirrors CreateOrderValidator.HaveAPickupWindow but can't
    // reuse it directly because the two commands are distinct types with no shared interface.

    RuleFor(c => c.Lines)
      .NotEmpty().WithMessage("An order must have at least one line.")
      .Must(lines => lines == null || lines.Count <= CreateOrderValidator.MaxLines)
      .WithMessage($"An order may have at most {CreateOrderValidator.MaxLines} lines.");

    RuleForEach(c => c.Lines).ChildRules(line =>
    {
      line.RuleFor(l => l.MenuItemId).NotEmpty().WithMessage("Each line must reference a menu item.");
      line.RuleFor(l => l.Quantity).GreaterThan(0).WithMessage("Line quantity must be greater than zero.");
    });
  }
}
