using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.StockAlerts;
using dotnet_campus_canteen.Features.StockAlerts;
using dotnet_campus_canteen.Features.StockAlerts.CheckStockAlerts;
using dotnet_campus_canteen.Features.StockAlerts.GetShoppingList;
using dotnet_campus_canteen.Features.StockAlerts.Realtime;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.StockAlerts;

/// <summary>
/// /api/v2/kitchen/stock-alerts, /api/v2/kitchen/shopping-list and the /hubs/stock SignalR hub,
/// on a fresh file database per test with a controlled forecast.
/// </summary>
public sealed class StockAlertsTests : IAsyncLifetime
{
    private const string AlertsUrl = "/api/v2/kitchen/stock-alerts";
    private const string CheckUrl = "/api/v2/kitchen/stock-alerts/check";
    private const string ShoppingUrl = "/api/v2/kitchen/shopping-list";

    private readonly StockAlertWebApplicationFactory _factory = new();
    private Guid _riceBowl;

    public async Task InitializeAsync()
    {
        await _factory.InitializeDatabaseAsync();

        // One dish made of rice; the forecast says 10 portions tomorrow. Every other dish predicts 0.
        using var scope = _factory.Services.CreateScope();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(12m, Currency.RON), "Bol cu orez", ingredients: [Ingredient.Rice]).Value;
        await scope.ServiceProvider.GetRequiredService<IMenuItemRepository>().AddAsync(item);
        _riceBowl = item.Id;
        _factory.Forecaster.PortionsPerDay[_riceBowl] = 10;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private HttpClient ClientFor(string? role)
    {
        var client = _factory.CreateClient();
        if (role is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        }

        return client;
    }

    private async Task SetRiceStockAsync(int quantity)
    {
        var response = await ClientFor(KeycloakRealmRoles.KitchenStaff).PutAsJsonAsync($"/api/v2/kitchen/stocks/{Ingredient.Rice}", new { Quantity = quantity });
        response.EnsureSuccessStatusCode();
    }

    // ---- Authorization ----

    public static TheoryData<string, string> Routes => new()
    {
        { "GET", AlertsUrl },
        { "POST", CheckUrl },
        { "GET", ShoppingUrl },
        { "GET", ShoppingUrl + "/csv" },
    };

    private static HttpRequestMessage Request(string method, string url) => new(new HttpMethod(method), url);

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Given_NoToken_When_CallingAStockRoute_Then_Returns401(string method, string url)
    {
        var response = await ClientFor(null).SendAsync(Request(method, url));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Given_AStudent_When_CallingAStockRoute_Then_Returns403(string method, string url)
    {
        var response = await ClientFor(KeycloakRealmRoles.Student).SendAsync(Request(method, url));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(KeycloakRealmRoles.KitchenStaff)]
    [InlineData(KeycloakRealmRoles.Admin)]
    public async Task Given_KitchenOrAdmin_When_GettingAlerts_Then_Returns200WithTheRiceLevel(string role)
    {
        // Arrange: need 10 rice, stock 11 -> less than 20% to spare -> Warning.
        await SetRiceStockAsync(11);

        // Act
        var body = await ClientFor(role).GetFromJsonAsync<StockAlertsResponse>(AlertsUrl);

        // Assert
        body!.Date.Should().Be(DateOnly.FromDateTime(DateTime.Now).AddDays(1));
        body.Items.Single(i => i.Ingredient == Ingredient.Rice).Should().Be(new IngredientRiskDto(Ingredient.Rice, 11, 10, 0, StockLevel.Warning));
        body.Active.Should().ContainSingle(a => a.Ingredient == Ingredient.Rice && a.Level == StockLevel.Warning);
    }

    [Fact]
    public async Task Given_AnAlert_When_ReadingTheJson_Then_LevelsAreNumbersAndIngredientsAreNames()
    {
        // Arrange
        await SetRiceStockAsync(0);

        // Act
        var json = await ClientFor(KeycloakRealmRoles.KitchenStaff).GetStringAsync(AlertsUrl);

        // Assert
        json.Should().Contain("\"ingredient\":\"Rice\",\"inStock\":0,\"needed\":10,\"missing\":10,\"level\":2");
    }

    // ---- Shopping list ----

    [Fact]
    public async Task Given_AMargin_When_GettingTheShoppingList_Then_ReturnsWhatToBuy()
    {
        // Arrange: need 10, margin 50% -> 15, stock 4 -> buy 11.
        await SetRiceStockAsync(4);

        // Act
        var body = await ClientFor(KeycloakRealmRoles.KitchenStaff).GetFromJsonAsync<GetShoppingListResponse>($"{ShoppingUrl}?marginPercent=50");

        // Assert
        body!.MarginPercent.Should().Be(50);
        body.Items.Single(i => i.Ingredient == Ingredient.Rice).Should().Match<ShoppingListLineDto>(l =>
            l.Needed == 10 && l.NeededWithMargin == 15 && l.InStock == 4 && l.ToBuy == 11);
    }

    [Fact]
    public async Task Given_TheCsvRoute_When_Downloading_Then_ReturnsAUtf8CsvAttachment()
    {
        // Arrange
        await SetRiceStockAsync(4);
        var date = DateOnly.FromDateTime(DateTime.Now).AddDays(2);

        // Act
        var response = await ClientFor(KeycloakRealmRoles.Admin).GetAsync($"{ShoppingUrl}/csv?date={date:yyyy-MM-dd}&marginPercent=0");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        response.Content.Headers.ContentDisposition!.FileName.Should().Contain($"lista-cumparaturi-{date:yyyy-MM-dd}.csv");
        var text = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync());
        text.Should().StartWith("﻿Ingredient,Necesar,Necesar cu marjă,În stoc,De cumpărat,Preț unitar,Cost estimat\r\n");
        text.Should().Contain("\r\nRice,10,10,4,6,");
    }

    [Theory]
    [InlineData("?marginPercent=101")]
    [InlineData("?marginPercent=-1")]
    [InlineData("?date=2000-01-01")]
    public async Task Given_InvalidParameters_When_GettingTheShoppingList_Then_Returns400(string query)
    {
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff);
        (await kitchen.GetAsync(ShoppingUrl + query)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await kitchen.GetAsync(ShoppingUrl + "/csv" + query)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ---- SignalR ----

    [Fact]
    public async Task Given_AStudent_When_ConnectingToTheStockHub_Then_TheConnectionIsRefused()
    {
        // Arrange
        await using var student = _factory.CreateStockHubConnection(KeycloakRealmRoles.Student, "student-1");
        await using var anonymous = _factory.CreateStockHubConnection(null);

        // Act
        var connectStudent = async () => await student.StartAsync();
        var connectAnonymous = async () => await anonymous.StartAsync();

        // Assert
        await connectStudent.Should().ThrowAsync<HttpRequestException>().Where(e => e.StatusCode == HttpStatusCode.Forbidden);
        await connectAnonymous.Should().ThrowAsync<HttpRequestException>().Where(e => e.StatusCode == HttpStatusCode.Unauthorized);
        student.State.Should().Be(HubConnectionState.Disconnected);
    }

    [Fact]
    public async Task Given_StockDropsThenIsRestocked_When_Checking_Then_TheKitchenReceivesTheAlertAndItsResolutionLive()
    {
        // Arrange
        await SetRiceStockAsync(100);
        var received = new ConcurrentQueue<StockAlertChangeDto>();
        var critical = new TaskCompletionSource<StockAlertChangeDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolved = new TaskCompletionSource<StockAlertChangeDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var kitchen = _factory.CreateStockHubConnection(KeycloakRealmRoles.KitchenStaff, "cook-1");
        await using var admin = _factory.CreateStockHubConnection(KeycloakRealmRoles.Admin, "admin-1");
        var adminGotIt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        kitchen.On<StockAlertChangeDto>(StockAlertHub.StockAlertChangedMethod, change =>
        {
            received.Enqueue(change);
            if (change.Ingredient == Ingredient.Rice)
            {
                (change.Resolved ? resolved : critical).TrySetResult(change);
            }
        });
        admin.On<StockAlertChangeDto>(StockAlertHub.StockAlertChangedMethod, _ => adminGotIt.TrySetResult());
        await kitchen.StartAsync();
        await admin.StartAsync();

        var http = ClientFor(KeycloakRealmRoles.KitchenStaff);
        (await http.PostAsync(CheckUrl, null)).EnsureSuccessStatusCode(); // baseline: rice is fine

        // Act 1: rice drops under the need.
        await SetRiceStockAsync(3);
        var check = await (await http.PostAsync(CheckUrl, null)).Content.ReadFromJsonAsync<CheckStockAlertsResponse>();

        // Assert 1
        var alert = await critical.Task.WaitAsync(TimeSpan.FromSeconds(10));
        alert.Should().Match<StockAlertChangeDto>(c => c.Level == StockLevel.Critical && c.InStock == 3 && c.Needed == 10 && c.Missing == 7 && !c.Resolved);
        check!.Sent.Should().ContainSingle(c => c.Ingredient == Ingredient.Rice);
        await adminGotIt.Task.WaitAsync(TimeSpan.FromSeconds(10));

        // A second check with nothing changed sends nothing new.
        var again = await (await http.PostAsync(CheckUrl, null)).Content.ReadFromJsonAsync<CheckStockAlertsResponse>();
        again!.Sent.Should().BeEmpty();

        // Act 2: restocked.
        await SetRiceStockAsync(500);
        (await http.PostAsync(CheckUrl, null)).EnsureSuccessStatusCode();

        // Assert 2
        var done = await resolved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        done.Level.Should().Be(StockLevel.Ok);
        received.Count(c => c.Ingredient == Ingredient.Rice).Should().Be(2);
        var state = await http.GetFromJsonAsync<StockAlertsResponse>(AlertsUrl);
        state!.Active.Should().NotContain(a => a.Ingredient == Ingredient.Rice);
    }

    [Fact]
    public async Task Given_RabbitMqIsDisabledInTesting_When_Checking_Then_AlertsStillArriveBecauseTheyBypassTheOutbox()
    {
        // Arrange: appsettings.Testing.json disables RabbitMQ and the outbox relay.
        var config = _factory.Services.GetRequiredService<IConfiguration>();
        config.GetValue<bool>("RabbitMq:Enabled").Should().BeFalse();
        await SetRiceStockAsync(0);
        var got = new TaskCompletionSource<StockAlertChangeDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var kitchen = _factory.CreateStockHubConnection(KeycloakRealmRoles.KitchenStaff);
        kitchen.On<StockAlertChangeDto>(StockAlertHub.StockAlertChangedMethod, c => got.TrySetResult(c));
        await kitchen.StartAsync();

        // Act
        (await ClientFor(KeycloakRealmRoles.KitchenStaff).PostAsync(CheckUrl, null)).EnsureSuccessStatusCode();

        // Assert
        (await got.Task.WaitAsync(TimeSpan.FromSeconds(10))).Ingredient.Should().Be(Ingredient.Rice);
    }
}
