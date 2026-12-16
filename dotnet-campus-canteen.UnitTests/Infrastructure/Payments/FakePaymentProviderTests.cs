using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Infrastructure.Payments;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Infrastructure.Payments;

public sealed class FakePaymentProviderTests
{
    private readonly FakePaymentProvider _provider = new();

    [Fact]
    public void Given_FakeProvider_Then_AutoConfirmsAndIsNamedFake()
    {
        _provider.AutoConfirms.Should().BeTrue();
        _provider.Name.Should().Be(PaymentOptions.FakeProvider);
    }

    [Fact]
    public async Task Given_OrderAndAmount_When_CreatingIntent_Then_ReturnsDeterministicReferenceAndNoClientSecret()
    {
        // Arrange
        var orderId = Guid.NewGuid();

        // Act
        var result = await _provider.CreatePaymentIntentAsync(orderId, 1500, Currency.RON);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.ProviderReference.Should().Be($"{FakePaymentProvider.ReferencePrefix}{orderId:N}");
        // No client secret: the fake provider confirms server-side, nothing for an SDK to do.
        result.Value.ClientSecret.Should().BeNull();
    }

    [Fact]
    public async Task Given_SameOrder_When_CreatingIntentTwice_Then_ReferenceIsStable()
    {
        var orderId = Guid.NewGuid();
        var first = await _provider.CreatePaymentIntentAsync(orderId, 100, Currency.EUR);
        var second = await _provider.CreatePaymentIntentAsync(orderId, 100, Currency.EUR);
        second.Value.ProviderReference.Should().Be(first.Value.ProviderReference);
    }
}
