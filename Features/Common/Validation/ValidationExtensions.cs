using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace dotnet_campus_canteen.Features.Common.Validation;

/// <summary>
/// Wires input validation: it registers the FluentValidation validators and wraps
/// the handlers that have one with <see cref="ValidatingCommandHandler{TCommand, TResponse}"/>.
/// A command WITHOUT a registered validator is not wrapped and runs exactly as before,
/// so validation is opt-in per command and adding it never changes unrelated handlers.
/// </summary>
public static class ValidationExtensions
{
  /// <summary>
  /// Registers every <see cref="IValidator{T}"/> found in this assembly. Call once,
  /// before the per-command <see cref="ValidateCommand{TCommand, TResponse}"/> wrappers.
  /// </summary>
  public static IServiceCollection AddInputValidators(this IServiceCollection services)
  {
    // Register validators explicitly rather than scanning the whole assembly:
    // a broad scan tries to instantiate unrelated internal types (e.g. EF
    // IEntityTypeConfiguration classes) and fails. Add one line per validator.
    services.AddScoped<
      FluentValidation.IValidator<dotnet_campus_canteen.Features.Orders.CreateOrder.CreateOrderCommand>,
      dotnet_campus_canteen.Features.Orders.CreateOrder.CreateOrderValidator>();
    services.AddScoped<
      FluentValidation.IValidator<dotnet_campus_canteen.Features.Me.CreateMyOrder.CreateMyOrderCommand>,
      dotnet_campus_canteen.Features.Me.CreateMyOrder.CreateMyOrderValidator>();
    services.AddScoped<
      FluentValidation.IValidator<dotnet_campus_canteen.Features.Me.CreateMyProfile.CreateMyProfileCommand>,
      dotnet_campus_canteen.Features.Me.CreateMyProfile.CreateMyProfileValidator>();
    return services;
  }

  /// <summary>
  /// Wraps an already-registered <c>ICommandHandler&lt;TCommand, TResponse&gt;</c> so the
  /// command is validated first. No-op registration order matters: register the real
  /// handler (AddScoped) BEFORE calling this. If no validator is registered for the
  /// command, the wrapper would fail to resolve, so only call this for validated commands.
  /// </summary>
  public static IServiceCollection ValidateCommand<TCommand, TResponse>(this IServiceCollection services)
  {
    // Capture the concrete handler registration and re-register the interface to resolve
    // the decorator around it.
    var descriptor = services.LastOrDefault(d =>
      d.ServiceType == typeof(ICommandHandler<TCommand, TResponse>));
    if (descriptor is null)
    {
      throw new InvalidOperationException(
        $"No ICommandHandler<{typeof(TCommand).Name}, {typeof(TResponse).Name}> is registered to validate. " +
        "Register the handler before calling ValidateCommand.");
    }

    services.Remove(descriptor);

    // Re-register the inner (concrete) handler under its implementation type so the
    // decorator can depend on it, then the interface resolves to the decorator.
    var implementationType = descriptor.ImplementationType
      ?? throw new InvalidOperationException(
        $"Handler for {typeof(TCommand).Name} must be registered by implementation type to be validated.");

    services.Add(new ServiceDescriptor(implementationType, implementationType, descriptor.Lifetime));
    services.Add(new ServiceDescriptor(
      typeof(ICommandHandler<TCommand, TResponse>),
      sp => new ValidatingCommandHandler<TCommand, TResponse>(
        (ICommandHandler<TCommand, TResponse>)sp.GetRequiredService(implementationType),
        sp.GetRequiredService<IValidator<TCommand>>()),
      descriptor.Lifetime));

    return services;
  }

  /// <summary>Same wrapper for the response-less <c>ICommandHandler&lt;TCommand&gt;</c> shape.</summary>
  public static IServiceCollection ValidateCommand<TCommand>(this IServiceCollection services)
  {
    var descriptor = services.LastOrDefault(d => d.ServiceType == typeof(ICommandHandler<TCommand>));
    if (descriptor is null)
    {
      throw new InvalidOperationException(
        $"No ICommandHandler<{typeof(TCommand).Name}> is registered to validate.");
    }

    services.Remove(descriptor);

    var implementationType = descriptor.ImplementationType
      ?? throw new InvalidOperationException(
        $"Handler for {typeof(TCommand).Name} must be registered by implementation type to be validated.");

    services.Add(new ServiceDescriptor(implementationType, implementationType, descriptor.Lifetime));
    services.Add(new ServiceDescriptor(
      typeof(ICommandHandler<TCommand>),
      sp => new ValidatingCommandHandler<TCommand>(
        (ICommandHandler<TCommand>)sp.GetRequiredService(implementationType),
        sp.GetRequiredService<IValidator<TCommand>>()),
      descriptor.Lifetime));

    return services;
  }
}
