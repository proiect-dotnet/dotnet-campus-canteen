using System.Net;
using System.Text;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.UnitTests.Infrastructure.ExchangeRates;

/// <summary>
/// The provider parses the Frankfurter v2 single-pair body and validates the rate. The exact
/// shape verified against the live API is:
/// <c>{"date":"2026-12-16","base":"EUR","quote":"RON","rate":5.3556}</c>
/// — the parsed field is the top-level numeric <c>rate</c> (RON per 1 EUR). No real network
/// is used: a fake HttpMessageHandler returns canned bodies.
/// </summary>
public class FrankfurterExchangeRateProviderTests
{
  // The realistic body shape verified against https://api.frankfurter.dev/v2/rate/eur/ron.
  private const string RealisticBody = """{"date":"2026-12-16","base":"EUR","quote":"RON","rate":5.3556}""";

  [Fact]
  public void Given_RealisticFrankfurterBody_When_Parsing_Then_ReturnsRateField()
  {
    var result = FrankfurterExchangeRateProvider.ParseRonPerEur(RealisticBody);

    result.IsSuccess.Should().BeTrue();
    result.Value.Should().Be(5.3556m);
  }

  [Theory]
  [InlineData("""{"date":"2026-12-16","base":"EUR","quote":"RON","rate":0}""")]        // non-positive
  [InlineData("""{"date":"2026-12-16","base":"EUR","quote":"RON","rate":-4.97}""")]    // negative
  [InlineData("""{"date":"2026-12-16","base":"EUR","quote":"RON","rate":1}""")]        // on lower bound (exclusive)
  [InlineData("""{"date":"2026-12-16","base":"EUR","quote":"RON","rate":100}""")]      // on upper bound (exclusive)
  [InlineData("""{"date":"2026-12-16","base":"EUR","quote":"RON","rate":9999999}""")]  // out of range
  public void Given_OutOfRangeRate_When_Parsing_Then_Fails(string body)
  {
    var result = FrankfurterExchangeRateProvider.ParseRonPerEur(body);

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("ExchangeRate.OutOfRange");
  }

  [Theory]
  [InlineData("""{"date":"2026-12-16","base":"EUR","quote":"RON","rate":"garbage"}""")] // rate not numeric
  [InlineData("""{"date":"2026-12-16","base":"EUR","quote":"RON"}""")]                   // rate missing
  [InlineData("""{"rate":null}""")]                                                       // rate null
  [InlineData("[1,2,3]")]                                                                   // not an object
  public void Given_MissingOrNonNumericRate_When_Parsing_Then_FailsAsMalformed(string body)
  {
    var result = FrankfurterExchangeRateProvider.ParseRonPerEur(body);

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("ExchangeRate.Malformed");
  }

  [Theory]
  [InlineData("not json at all")]
  [InlineData("{ broken")]
  [InlineData("")]
  public void Given_MalformedJson_When_Parsing_Then_FailsAsMalformed(string body)
  {
    var result = FrankfurterExchangeRateProvider.ParseRonPerEur(body);

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("ExchangeRate.Malformed");
  }

  [Fact]
  public async Task Given_SuccessfulHttp_When_Fetching_Then_ReturnsRate()
  {
    var provider = BuildProvider(HttpStatusCode.OK, RealisticBody);

    var result = await provider.GetRonPerEurAsync();

    result.IsSuccess.Should().BeTrue();
    result.Value.Should().Be(5.3556m);
  }

  [Fact]
  public async Task Given_NonSuccessStatus_When_Fetching_Then_FailsWithHttpError()
  {
    var provider = BuildProvider(HttpStatusCode.ServiceUnavailable, "oops");

    var result = await provider.GetRonPerEurAsync();

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("ExchangeRate.HttpError");
  }

  [Fact]
  public async Task Given_TransportFailure_When_Fetching_Then_FailsAsUnreachable()
  {
    var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("no network"));
    var provider = BuildProvider(handler);

    var result = await provider.GetRonPerEurAsync();

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("ExchangeRate.Unreachable");
  }

  private static FrankfurterExchangeRateProvider BuildProvider(HttpStatusCode status, string body) =>
    BuildProvider(new StubHttpMessageHandler(_ => new HttpResponseMessage(status)
    {
      Content = new StringContent(body, Encoding.UTF8, "application/json"),
    }));

  private static FrankfurterExchangeRateProvider BuildProvider(StubHttpMessageHandler handler)
  {
    var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.frankfurter.dev/") };
    var factory = new StubHttpClientFactory(client);
    var options = Options.Create(new ExchangeRateOptions { BaseCurrency = "EUR", QuoteCurrency = "RON" });
    return new FrankfurterExchangeRateProvider(factory, options, NullLogger<FrankfurterExchangeRateProvider>.Instance);
  }

  private sealed class StubHttpClientFactory : IHttpClientFactory
  {
    private readonly HttpClient _client;
    public StubHttpClientFactory(HttpClient client) => _client = client;
    public HttpClient CreateClient(string name) => _client;
  }

  private sealed class StubHttpMessageHandler : HttpMessageHandler
  {
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
    public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(_responder(request));
  }
}
