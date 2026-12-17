using FluentValidation;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

/// <summary>
/// INPUT-SHAPE validation for creating an order. Covers only what makes the request
/// well-formed; it does NOT re-check business rules the domain owns:
///   - stock, order cutoff, no-show eligibility, allergens → stay in the handler/domain,
///   - the exact "start &lt; end" relation → enforced by <c>PickupWindow.Create</c>.
/// Here we only require that a pickup window is supplied at all (object OR Start/End pair),
/// that there is at least one line, and that each line is well-formed.
/// </summary>
public sealed class CreateOrderValidator : AbstractValidator<CreateOrderCommand>
{
  public const int MaxLines = 50;

  public CreateOrderValidator()
  {
    RuleFor(c => c)
      .Must(HaveAPickupWindow)
      .WithName("pickupWindow")
      .WithMessage("A pickup window is required: provide PickupWindow or both Start and End.");

    RuleFor(c => c.Lines)
      .NotEmpty().WithMessage("An order must have at least one line.")
      .Must(lines => lines == null || lines.Count <= MaxLines)
      .WithMessage($"An order may have at most {MaxLines} lines.");

    RuleForEach(c => c.Lines).ChildRules(line =>
    {
      line.RuleFor(l => l.MenuItemId).NotEmpty().WithMessage("Each line must reference a menu item.");
      line.RuleFor(l => l.Quantity).GreaterThan(0).WithMessage("Line quantity must be greater than zero.");
    });
  }

  // A window is present if the object is given, or both loose Start and End are given.
  internal static bool HaveAPickupWindow(CreateOrderCommand c) =>
    c.PickupWindow is not null || (c.Start.HasValue && c.End.HasValue);
}
