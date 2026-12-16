using System.Globalization;
using System.Text.Json;
using dotnet_campus_canteen.Domain.Common;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// Fetches the RON-per-EUR rate from the free, key-less Frankfurter API
/// (https://api.frankfurter.dev). The v2 single-pair endpoint
/// <c>GET /v2/rate/eur/ron</c> returns a body shaped like:
/// <code>{"date":"2026-12-16","base":"EUR","quote":"RON","rate":5.3556}</code>
/// The value we want is the <c>rate</c> field: RON per 1 EUR.
///
/// The response is untrusted data: we parse defensively, extract only the numeric
/// <c>rate</c>, and validate it is a positive, finite decimal in a sane range before
/// returning success. Any transport error, timeout, non-success status, malformed body,
/// or out-of-range value becomes a <see cref="Result{T}"/> failure — we never throw out of
/// here and never execute anything from the response.
/// </summary>
public class FrankfurterExchangeRateProvider : IExchangeRateProvider
{
  /// <summary>Named HttpClient registered in <see cref="ExchangeRateExtensions"/>.</summary>
  public const string HttpClientName = "FrankfurterExchangeRate";

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly IHttpClientFactory _httpClientFactory;
  private readonly ExchangeRateOptions _options;
  private readonly ILogger<FrankfurterExchangeRateProvider> _logger;

  public FrankfurterExchangeRateProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<ExchangeRateOptions> options,
    ILogger<FrankfurterExchangeRateProvider> logger)
  {
    _httpClientFactory = httpClientFactory;
    _options = options.Value;
    _logger = logger;
  }

  public async Task<Result<decimal>> GetRonPerEurAsync(CancellationToken cancellationToken = default)
  {
    // Path segments: /v2/rate/{base}/{quote}, lower-cased per the API.
    var baseCurrency = _options.BaseCurrency.ToLowerInvariant();
    var quoteCurrency = _options.QuoteCurrency.ToLowerInvariant();
    var requestUri = $"v2/rate/{baseCurrency}/{quoteCurrency}";

    try
    {
      var client = _httpClientFactory.CreateClient(HttpClientName);
      using var response = await client.GetAsync(requestUri, cancellationToken);

      if (!response.IsSuccessStatusCode)
      {
        return Result.Failure<decimal>(new Error(
          "ExchangeRate.HttpError",
          $"Frankfurter returned {(int)response.StatusCode} for {requestUri}."));
      }

      await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
      return ParseRonPerEur(stream);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
    {
      // Transport failure or timeout (short HttpClient.Timeout). Caller keeps the fallback.
      return Result.Failure<decimal>(new Error(
        "ExchangeRate.Unreachable",
        $"Could not fetch exchange rate: {ex.Message}"));
    }
  }

  /// <summary>
  /// Parses the Frankfurter single-pair body and extracts the validated <c>rate</c>.
  /// Exposed for direct unit testing against a realistic JSON body.
  /// </summary>
  internal static Result<decimal> ParseRonPerEur(Stream jsonStream)
  {
    try
    {
      using var document = JsonDocument.Parse(jsonStream);
      return ExtractRate(document.RootElement);
    }
    catch (JsonException)
    {
      return Result.Failure<decimal>(new Error("ExchangeRate.Malformed", "Response was not valid JSON."));
    }
  }

  /// <summary>Overload for parsing a JSON string (used by tests).</summary>
  internal static Result<decimal> ParseRonPerEur(string json)
  {
    try
    {
      using var document = JsonDocument.Parse(json);
      return ExtractRate(document.RootElement);
    }
    catch (JsonException)
    {
      return Result.Failure<decimal>(new Error("ExchangeRate.Malformed", "Response was not valid JSON."));
    }
  }

  private static Result<decimal> ExtractRate(JsonElement root)
  {
    if (root.ValueKind != JsonValueKind.Object ||
        !root.TryGetProperty("rate", out var rateElement) ||
        rateElement.ValueKind != JsonValueKind.Number)
    {
      return Result.Failure<decimal>(new Error(
        "ExchangeRate.Malformed",
        "Response did not contain a numeric 'rate' field."));
    }

    // Read the raw token and parse with invariant culture so we neither lose precision nor
    // let a locale decide the decimal separator. A number too large for decimal throws and
    // is treated as out of range below.
    decimal ronPerEur;
    try
    {
      if (!rateElement.TryGetDecimal(out ronPerEur))
      {
        var raw = rateElement.GetRawText();
        if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out ronPerEur))
        {
          return Result.Failure<decimal>(new Error("ExchangeRate.Malformed", $"Rate '{raw}' is not a decimal."));
        }
      }
    }
    catch (Exception ex) when (ex is FormatException or OverflowException)
    {
      return Result.Failure<decimal>(new Error("ExchangeRate.OutOfRange", "Rate was not a usable decimal."));
    }

    if (!ExchangeRateValidation.IsPlausible(ronPerEur))
    {
      return Result.Failure<decimal>(new Error(
        "ExchangeRate.OutOfRange",
        $"Rate {ronPerEur} is outside the plausible range " +
        $"({ExchangeRateValidation.MinRonPerEur}, {ExchangeRateValidation.MaxRonPerEur})."));
    }

    return Result.Success(ronPerEur);
  }
}
