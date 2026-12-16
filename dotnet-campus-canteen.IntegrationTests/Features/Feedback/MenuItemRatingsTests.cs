using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;
using dotnet_campus_canteen.Features.Feedback.GetMenuItemRatings;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Feedback;

/// <summary>
/// GET /api/v2/kitchen/feedback/menuitems and the optional rating fields of the student menu.
/// Feedback is seeded through the real repositories into this test's own in-memory SQLite database.
/// </summary>
public class MenuItemRatingsTests : IntegrationTestBase
{
    private const string Url = "/api/v2/kitchen/feedback/menuitems";
    private const string StudentFirstName = "Ioana";
    private const string StudentLastName = "Popescu-Test";

    private HttpClient ClientFor(string? role)
    {
        var client = Factory.CreateClient();
        if (role is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        }

        return client;
    }

    private async Task<Guid> CreateMenuItemAsync(string name)
    {
        using var scope = Factory.Services.CreateScope();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(15m, Currency.RON), name, ingredients: [Ingredient.Rice]).Value;
        (await scope.ServiceProvider.GetRequiredService<IMenuItemRepository>().AddAsync(item)).IsSuccess.Should().BeTrue();
        return item.Id;
    }

    /// <summary>Seeds <paramref name="count"/> PickedUp orders of one student, each with feedback.</summary>
    private async Task RateAsync(Guid menuItemId, int count, int score, string? comment = null)
    {
        using var scope = Factory.Services.CreateScope();
        var students = scope.ServiceProvider.GetRequiredService<IStudentRepository>();
        var orders = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var feedbacks = scope.ServiceProvider.GetRequiredService<IOrderFeedbackRepository>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        for (var i = 0; i < count; i++)
        {
            var student = Student.Create(Guid.NewGuid(), StudentFirstName, StudentLastName, $"07{Random.Shared.Next(10000000, 99999999)}").Value;
            (await students.AddAsync(student)).IsSuccess.Should().BeTrue();

            var start = DateTime.Today.AddHours(12);
            var line = OrderLine.Create(Guid.NewGuid(), menuItemId, 1, new Price(15m, Currency.RON)).Value;
            var order = Order.Create(Guid.NewGuid(), student.Id, PickupWindow.Create(start, start.AddMinutes(15)).Value, [line]).Value;
            order.Confirm(clock.GetUtcNow(), new ReadyTimeEstimate(10, 14));
            order.MarkReady();
            order.MarkPickedUp();
            (await orders.AddAsync(order)).IsSuccess.Should().BeTrue();

            var feedback = OrderFeedback.Create(Guid.NewGuid(), order, student.Id, score, comment, clock).Value;
            (await feedbacks.AddAsync(feedback)).IsSuccess.Should().BeTrue();
        }
    }

    [Fact]
    public async Task Given_NoToken_When_GettingRatings_Then_Returns401()
    {
        // Act
        var response = await ClientFor(null).GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_AStudent_When_GettingRatings_Then_Returns403()
    {
        // Act
        var response = await ClientFor(KeycloakRealmRoles.Student).GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(KeycloakRealmRoles.KitchenStaff)]
    [InlineData(KeycloakRealmRoles.Admin)]
    public async Task Given_KitchenOrAdmin_When_GettingRatings_Then_Returns200WithTheAggregatedDishes(string role)
    {
        // Arrange
        var soup = await CreateMenuItemAsync("Ciorbă de legume");
        var pasta = await CreateMenuItemAsync("Paste carbonara");
        await RateAsync(soup, 5, 5);
        await RateAsync(pasta, 2, 1, "prea sărate");

        // Act
        var response = await ClientFor(role).GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetMenuItemRatingsResponse>();
        body!.MinRatings.Should().Be(5);
        body.TotalRatings.Should().Be(7);
        body.Items.Select(i => i.Name).Should().Equal("Ciorbă de legume", "Paste carbonara");
        body.Items[0].Should().Match<MenuItemRatingDto>(i => i.EnoughRatings && i.SmoothedRating == 4.3 && i.RatingCount == 5);
        body.Items[1].Should().Match<MenuItemRatingDto>(i => !i.EnoughRatings && i.SmoothedRating == null && i.RatingCount == 2);
        body.Items[1].Distribution.Should().Equal(2, 0, 0, 0, 0);
        body.Items[1].RecentComments.Should().HaveCount(2).And.OnlyContain(c => c.Comment == "prea sărate");
    }

    [Fact]
    public async Task Given_FeedbackWithComments_When_GettingRatings_Then_TheResponseHasNoStudentDataAndHtmlStaysText()
    {
        // Arrange
        var soup = await CreateMenuItemAsync("Ciorbă");
        await RateAsync(soup, 1, 2, "<b>rece</b>");

        // Act
        var json = await (await ClientFor(KeycloakRealmRoles.KitchenStaff).GetAsync(Url)).Content.ReadAsStringAsync();

        // Assert
        json.Should().NotContainEquivalentOf("studentId");
        json.Should().NotContainEquivalentOf("studentName");
        json.Should().NotContain(StudentFirstName).And.NotContain(StudentLastName);
        var body = System.Text.Json.JsonSerializer.Deserialize<GetMenuItemRatingsResponse>(json, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        body!.Items.Single().RecentComments.Single().Comment.Should().Be("<b>rece</b>", "the comment is returned as plain text, never as markup");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public async Task Given_AnInvalidCommentsLimit_When_GettingRatings_Then_Returns400(int comments)
    {
        // Act
        var response = await ClientFor(KeycloakRealmRoles.KitchenStaff).GetAsync($"{Url}?comments={comments}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Given_RatedDishes_When_AStudentBrowsesTheMenu_Then_TheOptionalRatingFieldsAreFilled()
    {
        // Arrange
        var soup = await CreateMenuItemAsync("Ciorbă");
        var pasta = await CreateMenuItemAsync("Paste");
        await RateAsync(soup, 5, 1);
        await RateAsync(pasta, 1, 5);

        // Act
        var items = await ClientFor(KeycloakRealmRoles.Student).GetFromJsonAsync<List<GetMenuItemsResponse>>("/api/v2/student/menuitem");

        // Assert: existing fields unchanged, new fields added.
        items!.Single(i => i.Id == soup).Should().Match<GetMenuItemsResponse>(i =>
            i.AverageRating == 1 && i.RatingCount == 5 && i.SmoothedRating == 2.3 && i.EnoughRatings == true);
        items!.Single(i => i.Id == pasta).Should().Match<GetMenuItemsResponse>(i =>
            i.AverageRating == 5 && i.RatingCount == 1 && i.SmoothedRating == null && i.EnoughRatings == false);
    }

    [Fact]
    public async Task Given_RatingsBelowTheMinimum_When_SuggestingAMenu_Then_TheSuggestionIsIdenticalToTheOneWithoutFeedback()
    {
        // Arrange
        var soup = await CreateMenuItemAsync("Ciorbă");
        await CreateMenuItemAsync("Paste");
        await CreateMenuItemAsync("Salată");
        using (var scope = CreateDbScope())
        {
            await scope.Db.Database.ExecuteSqlRawAsync("UPDATE Stocks SET Quantity = 100000");
        }

        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff);
        const string suggestionUrl = "/api/v2/kitchen/dailymenus/suggestion?size=3";
        var before = await kitchen.GetStringAsync(suggestionUrl);

        // Act: 4 ratings of 1 star (minimum is 5) must change nothing.
        await RateAsync(soup, 4, 1);
        var after = await kitchen.GetStringAsync(suggestionUrl);

        // Assert
        after.Should().Be(before);
        var body = System.Text.Json.JsonSerializer.Deserialize<GetDailyMenuSuggestionResponse>(after, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        body!.Items.Should().OnlyContain(i => !i.Reason.Contains("student rating"));
    }
}
