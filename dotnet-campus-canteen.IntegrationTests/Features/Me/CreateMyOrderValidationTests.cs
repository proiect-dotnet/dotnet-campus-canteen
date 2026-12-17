using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Me;

/// <summary>
/// End-to-end checks that input-shape validation (FluentValidation decorator) runs on
/// POST /api/v2/me/orders and returns 400 BEFORE the handler, while BUSINESS failures
/// still come from the handler with their own error (not "ValidationFailed").
/// </summary>
public class CreateMyOrderValidationTests : MeTestBase
{
    [Fact]
    public async Task Given_EmptyLines_When_PlacingOrder_Then_Returns400()
    {
        var student = StudentClientFor("val-empty-lines");
        await CreateProfileAsync(student, "0744900001");
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);

        var res = await student.PostAsJsonAsync("/api/v2/me/orders", new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = Array.Empty<object>(),
        });

        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await res.Content.ReadAsStringAsync();
        body.Should().Contain("at least one line");
    }

    [Fact]
    public async Task Given_ZeroQuantity_When_PlacingOrder_Then_Returns400()
    {
        var itemId = await CreateOrderableMenuItemAsync();
        var student = StudentClientFor("val-zero-qty");
        await CreateProfileAsync(student, "0744900002");
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);

        var res = await student.PostAsJsonAsync("/api/v2/me/orders", new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = itemId, Quantity = 0 } },
        });

        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await res.Content.ReadAsStringAsync();
        body.Should().Contain("greater than zero");
    }

    [Fact]
    public async Task Given_NoPickupWindow_When_PlacingOrder_Then_Returns400()
    {
        var itemId = await CreateOrderableMenuItemAsync();
        var student = StudentClientFor("val-no-window");
        await CreateProfileAsync(student, "0744900003");

        var res = await student.PostAsJsonAsync("/api/v2/me/orders", new
        {
            Lines = new[] { new { MenuItemId = itemId, Quantity = 1 } },
        });

        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await res.Content.ReadAsStringAsync();
        body.Should().Contain("pickup window");
    }

    [Fact]
    public async Task Given_ValidShapeButUnknownItem_When_PlacingOrder_Then_FailsWithBusinessError_Not_Validation()
    {
        // Well-formed input (passes validation) but the menu item does not exist: the handler's
        // business rule must reject it, and the message must NOT be the validation message.
        var student = StudentClientFor("val-business");
        await CreateProfileAsync(student, "0744900004");
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);

        var res = await student.PostAsJsonAsync("/api/v2/me/orders", new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = Guid.NewGuid(), Quantity = 1 } },
        });

        // Not a 400-from-validation: the body must not carry the input-shape messages.
        var body = await res.Content.ReadAsStringAsync();
        body.Should().NotContain("at least one line");
        body.Should().NotContain("greater than zero");
        // It is a business failure (NotFound/BadRequest from the handler), not a 201.
        res.StatusCode.Should().NotBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Given_ValidOrder_When_PlacingOrder_Then_Succeeds()
    {
        var itemId = await CreateOrderableMenuItemAsync();
        var student = StudentClientFor("val-happy");
        await CreateProfileAsync(student, "0744900005");

        var res = await student.PostAsJsonAsync("/api/v2/me/orders", TomorrowOrder(itemId));

        res.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
