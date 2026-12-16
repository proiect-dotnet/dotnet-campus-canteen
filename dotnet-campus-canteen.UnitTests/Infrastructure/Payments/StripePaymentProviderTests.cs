using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Infrastructure.Payments;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Stripe;

namespace dotnet_campus_canteen.Tests.Infrastructure.Payments;

public sealed class StripePaymentProviderTests
{
    /// <summary>
    /// Captures the options passed to Stripe and returns a canned PaymentIntent, or throws a
    /// simulated Stripe failure — no network. Lets us assert the amount/currency/metadata the
    /// provider builds and that exceptions become failure Results.
    /// </summary>
    private sealed class FakeStripeClient : IStripePaymentIntentClient
    {
        public PaymentIntentCreateOptions? CapturedOptions { get; private set; }
        public Exception? ThrowOnCreate { get; init; }
        public PaymentIntent Result { get; init; } = new() { Id = "pi_test_123", ClientSecret = "pi_test_123_secret_abc" };

        public Task<PaymentIntent> CreateAsync(PaymentIntentCreateOptions options, CancellationToken cancellationToken)
        {
            CapturedOptions = options;
            if (ThrowOnCreate is not null)
            {
                throw ThrowOnCreate;
            }

            return Task.FromResult(Result);
        }
    }

    private static StripePaymentProvider CreateProvider(IStripePaymentIntentClient client) =>
        new(client, NullLogger<StripePaymentProvider>.Instance);

    [Fact]
    public void Given_StripeProvider_Then_DoesNotAutoConfirmAndIsNamedStripe()
    {
        var provider = CreateProvider(new FakeStripeClient());

        provider.AutoConfirms.Should().BeFalse();
        provider.Name.Should().Be(PaymentOptions.StripeProvider);
    }

    [Theory]
    [InlineData(Currency.RON, "ron")]
    [InlineData(Currency.EUR, "eur")]
    [InlineData(Currency.USD, "usd")]
    public void Given_Currency_When_Mapping_Then_ReturnsLowercaseIsoCode(Currency currency, string expected)
    {
        StripePaymentProvider.ToStripeCurrency(currency).Should().Be(expected);
    }

    [Fact]
    public async Task Given_Order_When_CreatingIntent_Then_SendsAmountCurrencyAndMetadataToStripe()
    {
        // Arrange
        var fake = new FakeStripeClient();
        var provider = CreateProvider(fake);
        var orderId = Guid.NewGuid();

        // Act
        var result = await provider.CreatePaymentIntentAsync(orderId, 2599, Currency.RON);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.ProviderReference.Should().Be("pi_test_123");
        result.Value.ClientSecret.Should().Be("pi_test_123_secret_abc");

        fake.CapturedOptions.Should().NotBeNull();
        fake.CapturedOptions!.Amount.Should().Be(2599);
        fake.CapturedOptions.Currency.Should().Be("ron");
        fake.CapturedOptions.AutomaticPaymentMethods!.Enabled.Should().BeTrue();
        fake.CapturedOptions.Metadata.Should().ContainKey("orderId")
            .WhoseValue.Should().Be(orderId.ToString());
    }

    [Fact]
    public async Task Given_StripeThrows_When_CreatingIntent_Then_ReturnsProviderErrorFailure()
    {
        // Arrange — simulate a Stripe API rejection without any network call.
        var stripeException = new StripeException("card_declined")
        {
            StripeError = new StripeError { Message = "Your card was declined." },
        };
        var fake = new FakeStripeClient { ThrowOnCreate = stripeException };
        var provider = CreateProvider(fake);

        // Act
        var result = await provider.CreatePaymentIntentAsync(Guid.NewGuid(), 1000, Currency.EUR);

        // Assert — wrapped into a Result failure, nothing thrown out of the provider.
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("PaymentProviderError");
    }

    [Fact]
    public async Task Given_TransportError_When_CreatingIntent_Then_ReturnsProviderErrorFailure()
    {
        var fake = new FakeStripeClient { ThrowOnCreate = new HttpRequestException("connection reset") };
        var provider = CreateProvider(fake);

        var result = await provider.CreatePaymentIntentAsync(Guid.NewGuid(), 1000, Currency.USD);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("PaymentProviderError");
    }
}
