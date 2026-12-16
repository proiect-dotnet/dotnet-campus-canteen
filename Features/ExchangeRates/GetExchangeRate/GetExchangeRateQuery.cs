namespace dotnet_campus_canteen.Features.ExchangeRates.GetExchangeRate;

/// <summary>
/// Reads the effective display-only RON-per-EUR rate currently in use. Takes no input: the
/// rate is whatever the converter has already resolved (cached live value or fixed fallback).
/// Reading it never triggers a network fetch.
/// </summary>
public record GetExchangeRateQuery();
