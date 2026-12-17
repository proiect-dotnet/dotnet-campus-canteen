using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Common.Validation;
using FluentAssertions;
using FluentValidation;

namespace dotnet_campus_canteen.Tests.Features.Common.Validation;

public class ValidatingCommandHandlerTests
{
  // A tiny command + response to exercise the decorator in isolation.
  public sealed record SampleCommand(int Value);
  public sealed record SampleResponse(int Doubled);

  private sealed class SampleHandler : ICommandHandler<SampleCommand, SampleResponse>
  {
    public bool WasCalled { get; private set; }

    public Task<Result<SampleResponse>> HandleAsync(SampleCommand command)
    {
      WasCalled = true;
      return Task.FromResult(Result.Success(new SampleResponse(command.Value * 2)));
    }
  }

  private sealed class SampleValidator : AbstractValidator<SampleCommand>
  {
    public SampleValidator() => RuleFor(c => c.Value).GreaterThan(0);
  }

  [Fact]
  public async Task Given_InvalidCommand_When_Handling_Then_ReturnsValidationFailureAndDoesNotCallInner()
  {
    var inner = new SampleHandler();
    var sut = new ValidatingCommandHandler<SampleCommand, SampleResponse>(inner, new SampleValidator());

    var result = await sut.HandleAsync(new SampleCommand(0)); // fails GreaterThan(0)

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be(ValidationError.Code);
    result.Error.GetKind().Should().Be(ErrorKind.Validation); // → HTTP 400
    inner.WasCalled.Should().BeFalse("validation must short-circuit before the handler runs");
  }

  [Fact]
  public async Task Given_ValidCommand_When_Handling_Then_CallsInnerAndReturnsItsResult()
  {
    var inner = new SampleHandler();
    var sut = new ValidatingCommandHandler<SampleCommand, SampleResponse>(inner, new SampleValidator());

    var result = await sut.HandleAsync(new SampleCommand(21));

    result.IsSuccess.Should().BeTrue();
    result.Value.Doubled.Should().Be(42);
    inner.WasCalled.Should().BeTrue();
  }

  [Fact]
  public async Task Given_MultipleFailures_When_Handling_Then_AllMessagesAreReported()
  {
    var inner = new SampleHandler();
    var validator = new InlineValidator<SampleCommand>();
    validator.RuleFor(c => c.Value).GreaterThan(0).WithMessage("must be positive");
    validator.RuleFor(c => c.Value).LessThan(10).WithMessage("must be small");
    var sut = new ValidatingCommandHandler<SampleCommand, SampleResponse>(inner, validator);

    var result = await sut.HandleAsync(new SampleCommand(-5)); // only GreaterThan fails here

    result.IsFailure.Should().BeTrue();
    result.Error!.Message.Should().Contain("must be positive");
  }

  // ---- response-less shape ----

  public sealed record VoidCommand(string Name);

  private sealed class VoidHandler : ICommandHandler<VoidCommand>
  {
    public bool WasCalled { get; private set; }

    public Task<Result> HandleAsync(VoidCommand command)
    {
      WasCalled = true;
      return Task.FromResult(Result.Success());
    }
  }

  private sealed class VoidValidator : AbstractValidator<VoidCommand>
  {
    public VoidValidator() => RuleFor(c => c.Name).NotEmpty();
  }

  [Fact]
  public async Task Given_InvalidVoidCommand_When_Handling_Then_ShortCircuitsWith400()
  {
    var inner = new VoidHandler();
    var sut = new ValidatingCommandHandler<VoidCommand>(inner, new VoidValidator());

    var result = await sut.HandleAsync(new VoidCommand(""));

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be(ValidationError.Code);
    inner.WasCalled.Should().BeFalse();
  }

  [Fact]
  public async Task Given_ValidVoidCommand_When_Handling_Then_CallsInner()
  {
    var inner = new VoidHandler();
    var sut = new ValidatingCommandHandler<VoidCommand>(inner, new VoidValidator());

    var result = await sut.HandleAsync(new VoidCommand("ok"));

    result.IsSuccess.Should().BeTrue();
    inner.WasCalled.Should().BeTrue();
  }
}
