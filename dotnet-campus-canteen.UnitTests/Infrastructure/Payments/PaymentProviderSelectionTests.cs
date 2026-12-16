using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Infrastructure.Payments;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Infrastructure.Payments;

public sealed class PaymentProviderSelectionTests
{
    private static IServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        // StripePaymentProvider takes an ILogger; the real host registers logging, so add it here.
        services.AddLogging();
        // AddPayments reads the connection string indirectly only through the repo, which we do
        // not resolve here, so no DbContext registration is needed to test provider selection.
        services.AddPayments(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Given_NoFlag_When_Resolving_Then_UsesFakeProvider()
    {
        using var sp = (ServiceProvider)BuildProvider(new Dictionary<string, string?>());
        using var scope = sp.CreateScope();

        var provider = scope.ServiceProvider.GetRequiredService<IPaymentProvider>();

        provider.Should().BeOfType<FakePaymentProvider>();
        provider.Name.Should().Be(PaymentOptions.FakeProvider);
    }

    [Fact]
    public void Given_FakeFlag_When_Resolving_Then_UsesFakeProvider()
    {
        using var sp = (ServiceProvider)BuildProvider(new Dictionary<string, string?>
        {
            ["Payments:Provider"] = PaymentOptions.FakeProvider,
        });
        using var scope = sp.CreateScope();

        var provider = scope.ServiceProvider.GetRequiredService<IPaymentProvider>();

        provider.Should().BeOfType<FakePaymentProvider>();
    }

    [Fact]
    public void Given_StripeFlagWithSecretKey_When_Resolving_Then_UsesStripeProvider()
    {
        using var sp = (ServiceProvider)BuildProvider(new Dictionary<string, string?>
        {
            ["Payments:Provider"] = PaymentOptions.StripeProvider,
            ["Payments:Stripe:SecretKey"] = "sk_test_dummy_key",
        });
        using var scope = sp.CreateScope();

        var provider = scope.ServiceProvider.GetRequiredService<IPaymentProvider>();

        provider.Should().BeOfType<StripePaymentProvider>();
        provider.Name.Should().Be(PaymentOptions.StripeProvider);
        provider.AutoConfirms.Should().BeFalse();
    }

    [Fact]
    public void Given_StripeFlagWithoutSecretKey_When_Resolving_Then_FailsFast()
    {
        using var sp = (ServiceProvider)BuildProvider(new Dictionary<string, string?>
        {
            ["Payments:Provider"] = PaymentOptions.StripeProvider,
        });
        using var scope = sp.CreateScope();

        var act = () => scope.ServiceProvider.GetRequiredService<IPaymentProvider>();

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Payments:Stripe:SecretKey*");
    }
}
