using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Payments.ConfirmPayment;
using dotnet_campus_canteen.Features.Payments.FailPayment;
using dotnet_campus_canteen.Features.Payments.StripeWebhook;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Payments;

public sealed class StripeWebhookProcessorTests
{
    private const string WebhookSecret = "whsec_test_secret_do_not_use_in_prod";

    /// <summary>Records the commands it was asked to handle and returns a configurable result.</summary>
    private sealed class RecordingConfirmHandler : ICommandHandler<ConfirmPaymentCommand, ConfirmPaymentResponse>
    {
        public List<ConfirmPaymentCommand> Received { get; } = [];
        public Func<ConfirmPaymentCommand, Result<ConfirmPaymentResponse>> Respond { get; init; } =
            cmd => Result.Success(new ConfirmPaymentResponse(cmd.OrderId, OrderStatus.Placed, PaymentStatus.Succeeded));

        public Task<Result<ConfirmPaymentResponse>> HandleAsync(ConfirmPaymentCommand command)
        {
            Received.Add(command);
            return Task.FromResult(Respond(command));
        }
    }

    private sealed class RecordingFailHandler : ICommandHandler<FailPaymentCommand, FailPaymentResponse>
    {
        public List<FailPaymentCommand> Received { get; } = [];
        public Func<FailPaymentCommand, Result<FailPaymentResponse>> Respond { get; init; } =
            cmd => Result.Success(new FailPaymentResponse(cmd.OrderId, OrderStatus.Cancelled, PaymentStatus.Failed));

        public Task<Result<FailPaymentResponse>> HandleAsync(FailPaymentCommand command)
        {
            Received.Add(command);
            return Task.FromResult(Respond(command));
        }
    }

    private static StripeWebhookProcessor CreateProcessor(RecordingConfirmHandler confirm, RecordingFailHandler fail) =>
        new(confirm, fail, NullLogger<StripeWebhookProcessor>.Instance);

    // Builds a Stripe webhook event JSON for a payment_intent.* event.
    private static string EventJson(string type, string paymentIntentId, Guid orderId) => $$"""
    {
      "id": "evt_test_{{Guid.NewGuid():N}}",
      "object": "event",
      "type": "{{type}}",
      "data": {
        "object": {
          "id": "{{paymentIntentId}}",
          "object": "payment_intent",
          "metadata": { "orderId": "{{orderId}}" }
        }
      }
    }
    """;

    // Signs a raw body with Stripe's v1 scheme: HMAC-SHA256 over "{t}.{payload}" with the secret.
    private static string Sign(string payload, string secret, long? timestamp = null)
    {
        var t = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var signedPayload = $"{t}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(signedPayload));
        var signature = Convert.ToHexStringLower(hash);
        return $"t={t.ToString(CultureInfo.InvariantCulture)},v1={signature}";
    }

    [Fact]
    public async Task Given_ValidSignedSucceededEvent_When_Processing_Then_ConfirmsPaymentAndReturns200()
    {
        var orderId = Guid.NewGuid();
        var confirm = new RecordingConfirmHandler();
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.SucceededEvent, "pi_abc123", orderId);
        var signature = Sign(body, WebhookSecret);

        var result = await processor.ProcessAsync(body, signature, WebhookSecret);

        result.Should().Be(StripeWebhookResult.Processed);
        confirm.Received.Should().ContainSingle();
        confirm.Received[0].OrderId.Should().Be(orderId);
        confirm.Received[0].ProviderReference.Should().Be("pi_abc123");
        fail.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_WrongSignature_When_Processing_Then_Returns400AndInvokesNoCommand()
    {
        var orderId = Guid.NewGuid();
        var confirm = new RecordingConfirmHandler();
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.SucceededEvent, "pi_abc123", orderId);
        // Sign with a different secret -> forged signature from the endpoint's perspective.
        var forged = Sign(body, "whsec_attacker_secret");

        var result = await processor.ProcessAsync(body, forged, WebhookSecret);

        result.Should().Be(StripeWebhookResult.BadRequest);
        confirm.Received.Should().BeEmpty();
        fail.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MissingSignatureHeader_When_Processing_Then_Returns400AndInvokesNoCommand()
    {
        var confirm = new RecordingConfirmHandler();
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.SucceededEvent, "pi_abc123", Guid.NewGuid());

        var result = await processor.ProcessAsync(body, signatureHeader: null, WebhookSecret);

        result.Should().Be(StripeWebhookResult.BadRequest);
        confirm.Received.Should().BeEmpty();
        fail.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MissingWebhookSecret_When_Processing_Then_Returns400AndInvokesNoCommand()
    {
        var confirm = new RecordingConfirmHandler();
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.SucceededEvent, "pi_abc123", Guid.NewGuid());
        var signature = Sign(body, WebhookSecret);

        // No secret configured (e.g. Fake provider / Stripe not set up) -> cannot verify -> reject.
        var result = await processor.ProcessAsync(body, signature, webhookSecret: null);

        result.Should().Be(StripeWebhookResult.BadRequest);
        confirm.Received.Should().BeEmpty();
        fail.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ValidSignedFailedEvent_When_Processing_Then_FailsPaymentAndReturns200()
    {
        var orderId = Guid.NewGuid();
        var confirm = new RecordingConfirmHandler();
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.FailedEvent, "pi_fail1", orderId);
        var signature = Sign(body, WebhookSecret);

        var result = await processor.ProcessAsync(body, signature, WebhookSecret);

        result.Should().Be(StripeWebhookResult.Processed);
        fail.Received.Should().ContainSingle();
        fail.Received[0].OrderId.Should().Be(orderId);
        fail.Received[0].ProviderReference.Should().Be("pi_fail1");
        fail.Received[0].Expired.Should().BeFalse();
        confirm.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ValidSignedCanceledEvent_When_Processing_Then_FailsPaymentAndReturns200()
    {
        var orderId = Guid.NewGuid();
        var confirm = new RecordingConfirmHandler();
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.CanceledEvent, "pi_cancel1", orderId);
        var signature = Sign(body, WebhookSecret);

        var result = await processor.ProcessAsync(body, signature, WebhookSecret);

        result.Should().Be(StripeWebhookResult.Processed);
        fail.Received.Should().ContainSingle();
        fail.Received[0].OrderId.Should().Be(orderId);
    }

    [Fact]
    public async Task Given_UnknownEventType_When_Processing_Then_Returns200AndInvokesNoCommand()
    {
        var confirm = new RecordingConfirmHandler();
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson("charge.refunded", "pi_whatever", Guid.NewGuid());
        var signature = Sign(body, WebhookSecret);

        var result = await processor.ProcessAsync(body, signature, WebhookSecret);

        result.Should().Be(StripeWebhookResult.Processed);
        confirm.Received.Should().BeEmpty();
        fail.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DuplicateSucceededOnAlreadyConfirmedOrder_When_Processing_Then_Returns200NoError()
    {
        var orderId = Guid.NewGuid();
        // Simulate the second delivery: Order.ConfirmPayment() rejects a non-AwaitingPayment order.
        var confirm = new RecordingConfirmHandler
        {
            Respond = _ => Result.Failure<ConfirmPaymentResponse>(
                new Error("InvalidOrderStatusTransition", "Can't confirm payment for Order when status is Placed")),
        };
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.SucceededEvent, "pi_dup", orderId);
        var signature = Sign(body, WebhookSecret);

        var result = await processor.ProcessAsync(body, signature, WebhookSecret);

        // Idempotent: duplicate confirm is a no-op 200, not a 400/500.
        result.Should().Be(StripeWebhookResult.Processed);
        confirm.Received.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_DuplicateFailedOnAlreadyResolvedOrder_When_Processing_Then_Returns200NoError()
    {
        var orderId = Guid.NewGuid();
        var confirm = new RecordingConfirmHandler();
        var fail = new RecordingFailHandler
        {
            Respond = _ => Result.Failure<FailPaymentResponse>(
                new Error("InvalidOrderStatusTransition", "Can't cancel Order when status is Canceled")),
        };
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.FailedEvent, "pi_dupfail", orderId);
        var signature = Sign(body, WebhookSecret);

        var result = await processor.ProcessAsync(body, signature, WebhookSecret);

        result.Should().Be(StripeWebhookResult.Processed);
        fail.Received.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_RealConfirmFailure_When_Processing_Then_Returns400SoStripeRetries()
    {
        var orderId = Guid.NewGuid();
        // A genuine failure (e.g. persistence error) should NOT be swallowed as idempotent.
        var confirm = new RecordingConfirmHandler
        {
            Respond = _ => Result.Failure<ConfirmPaymentResponse>(
                new Error("OrderNotFound", "Order was not found")),
        };
        var fail = new RecordingFailHandler();
        var processor = CreateProcessor(confirm, fail);

        var body = EventJson(StripeWebhookProcessor.SucceededEvent, "pi_missing", orderId);
        var signature = Sign(body, WebhookSecret);

        var result = await processor.ProcessAsync(body, signature, WebhookSecret);

        result.Should().Be(StripeWebhookResult.BadRequest);
    }
}
