using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Features.Common.Validation;

/// <summary>
/// The single list of commands that get an input-validation decorator. Each entry wraps
/// an already-registered handler with <see cref="ValidatingCommandHandler{TCommand, TResponse}"/>.
/// Add one line per validated command here; the validator itself lives next to the command
/// and is picked up by <see cref="ValidationExtensions.AddInputValidators"/>.
///
/// Called from AddFeatureHandlers AFTER every handler is registered, so the wrappers can
/// find and decorate the concrete handlers. Commands not listed here run unwrapped.
/// </summary>
public static class ValidatedCommands
{
  public static IServiceCollection AddValidatedCommands(this IServiceCollection services)
  {
    // Order creation (both the admin/v1 path and the student /me path) — input-shape
    // validation (lines present, quantities positive, a pickup window supplied).
    services.ValidateCommand<
      dotnet_campus_canteen.Features.Orders.CreateOrder.CreateOrderCommand,
      dotnet_campus_canteen.Features.Orders.CreateOrder.CreateOrderResponse>();
    services.ValidateCommand<
      dotnet_campus_canteen.Features.Me.CreateMyOrder.CreateMyOrderCommand,
      dotnet_campus_canteen.Features.Orders.CreateOrder.CreateOrderResponse>();

    // Student profile creation — phone-number format at the API edge (the domain only
    // rejects a blank number). Names are length-bounded when present.
    services.ValidateCommand<
      dotnet_campus_canteen.Features.Me.CreateMyProfile.CreateMyProfileCommand,
      dotnet_campus_canteen.Features.Me.CreateMyProfile.CreateMyProfileResponse>();

    return services;
  }
}
