using dotnet_campus_canteen.Domain.Common;
using FluentValidation;

namespace dotnet_campus_canteen.Features.Common.Validation;

/// <summary>
/// Decorator over an <see cref="ICommandHandler{TCommand, TResponse}"/> that runs a
/// FluentValidation <see cref="IValidator{T}"/> on the command before the real handler.
/// On failure it returns a <see cref="Result{TResponse}"/> failure with the
/// <see cref="ValidationError"/> code (→ HTTP 400) and the inner handler is never called.
/// On success it delegates unchanged, so handlers that are not wrapped behave identically.
///
/// Only INPUT-SHAPE rules belong in the validator (required fields, ranges, formats).
/// BUSINESS rules (stock, cutoff, no-show) stay in the domain/handler and keep their own
/// error codes, so a sold-out item still returns its business error, not "ValidationFailed".
/// </summary>
public sealed class ValidatingCommandHandler<TCommand, TResponse> : ICommandHandler<TCommand, TResponse>
{
  private readonly ICommandHandler<TCommand, TResponse> _inner;
  private readonly IValidator<TCommand> _validator;

  public ValidatingCommandHandler(ICommandHandler<TCommand, TResponse> inner, IValidator<TCommand> validator)
  {
    _inner = inner;
    _validator = validator;
  }

  public async Task<Result<TResponse>> HandleAsync(TCommand command)
  {
    var validation = await _validator.ValidateAsync(command);
    if (!validation.IsValid)
    {
      var error = ValidationError.FromFailures(validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}"));
      return Result.Failure<TResponse>(error);
    }

    return await _inner.HandleAsync(command);
  }
}

/// <summary>
/// Same decorator for the response-less <see cref="ICommandHandler{TCommand}"/> shape.
/// </summary>
public sealed class ValidatingCommandHandler<TCommand> : ICommandHandler<TCommand>
{
  private readonly ICommandHandler<TCommand> _inner;
  private readonly IValidator<TCommand> _validator;

  public ValidatingCommandHandler(ICommandHandler<TCommand> inner, IValidator<TCommand> validator)
  {
    _inner = inner;
    _validator = validator;
  }

  public async Task<Result> HandleAsync(TCommand command)
  {
    var validation = await _validator.ValidateAsync(command);
    if (!validation.IsValid)
    {
      var error = ValidationError.FromFailures(validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}"));
      return Result.Failure(error);
    }

    return await _inner.HandleAsync(command);
  }
}
