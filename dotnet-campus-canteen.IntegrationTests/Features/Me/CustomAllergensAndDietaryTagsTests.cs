using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;
using dotnet_campus_canteen.Features.Me.GetMe;
using dotnet_campus_canteen.Features.Me.UpdateMyProfile;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;
using dotnet_campus_canteen.Infrastructure.Authentication;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Me;

public class CustomAllergensAndDietaryTagsTests : MeTestBase
{
    [Fact]
    public async Task Given_StudentProfileWithCustomAllergies_When_CreatingAndUpdating_Then_DeduplicatesCaseInsensitivelyAndChecksOrderConflict()
    {
        // Arrange
        var ana = StudentClientFor("ana-allergen");
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff, "cook-allergen");

        // Create profile with duplicate custom allergies differing by case & whitespace
        var createProfileRes = await ana.PostAsJsonAsync("/api/v2/me/profile", new
        {
            PhoneNumber = "0744200001",
            Allergies = new[] { Allergen.Gluten },
            CustomAllergies = new[] { "  Kiwi  ", "kiwi", "Coriandru" }
        });
        createProfileRes.StatusCode.Should().Be(HttpStatusCode.Created);

        // Verify GET /api/v2/me returns normalized deduplicated custom allergies
        var meRes = await ana.GetAsync("/api/v2/me");
        meRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await meRes.Content.ReadFromJsonAsync<GetMeResponse>();
        me!.Student!.CustomAllergies.Should().Equal("Kiwi", "Coriandru");

        // Update profile via PUT /api/v2/me/profile
        var updateRes = await ana.PutAsJsonAsync("/api/v2/me/profile", new
        {
            PhoneNumber = "0744200002",
            Allergies = new[] { Allergen.Gluten },
            CustomAllergies = new[] { "  Kiwi ", "KIWI", "Susan   negru" }
        });
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedProfile = await updateRes.Content.ReadFromJsonAsync<UpdateMyProfileResponse>();
        updatedProfile!.CustomAllergies.Should().Equal("Kiwi", "Susan negru");

        // Invalid short custom allergen -> 400
        var invalidRes = await ana.PutAsJsonAsync("/api/v2/me/profile", new
        {
            CustomAllergies = new[] { "x" }
        });
        invalidRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Kitchen creates dish with lowercase "kiwi" custom allergen + dietary tags
        var createItemRes = await kitchen.PostAsJsonAsync("/api/v2/kitchen/menuitem", new
        {
            Name = "Tarta Kiwi",
            Price = 14.50m,
            Currency = Currency.RON,
            Ingredients = new[] { Ingredient.Potato },
            CustomAllergens = new[] { "kiwi", "KIWI" },
            DietaryTags = new[] { "post", "vegan", "fara lactoza" }
        });
        createItemRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdItem = await createItemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        await kitchen.PutAsJsonAsync($"/api/v2/kitchen/stocks/{Ingredient.Potato}", new { Quantity = 50 });

        // Order without acknowledgeAllergens -> 409 Conflict (AllergenConflict)
        var start = DateTime.UtcNow.Date.AddDays(2).AddHours(12);
        var conflictOrderRes = await ana.PostAsJsonAsync("/api/v2/me/orders", new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = createdItem!.Id, Quantity = 1 } },
            AcknowledgeAllergens = false
        });
        conflictOrderRes.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await conflictOrderRes.Content.ReadAsStringAsync()).Should().Contain("kiwi");

        // Order with acknowledgeAllergens = true -> 201 Created
        var ackOrderRes = await ana.PostAsJsonAsync("/api/v2/me/orders", new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = createdItem.Id, Quantity = 1 } },
            AcknowledgeAllergens = true
        });
        ackOrderRes.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Given_MenuItemWithDietaryTagsAndCustomAllergens_When_UpdatingAndQuerying_Then_ReturnsNormalizedTagsAndFilters()
    {
        // Arrange
        var student = StudentClientFor("student-diet");
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff, "cook-diet");

        var veganItemRes = await kitchen.PostAsJsonAsync("/api/v2/kitchen/menuitem", new
        {
            Name = "Supă cremă de legume",
            Price = 12.00m,
            Currency = Currency.RON,
            Ingredients = new[] { Ingredient.Potato, Ingredient.Tomato },
            CustomAllergens = new[] { "  Telina  ", "telina" },
            DietaryTags = new[] { "Post", "Vegan", "Vegetarian", "Fără lactoză" }
        });
        veganItemRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var veganItem = await veganItemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var burgerRes = await kitchen.PostAsJsonAsync("/api/v2/kitchen/menuitem", new
        {
            Name = "Burger clasic",
            Price = 20.00m,
            Currency = Currency.RON,
            Ingredients = new[] { Ingredient.Bun, Ingredient.BeefPatty }
        });
        burgerRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var burger = await burgerRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        // Invalid dietary tag -> 400
        var invalidTagRes = await kitchen.PostAsJsonAsync("/api/v2/kitchen/menuitem", new
        {
            Name = "Test",
            Price = 10m,
            Currency = Currency.RON,
            DietaryTags = new[] { "InvalidTag" }
        });
        invalidTagRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Update existing item tags & custom allergens
        var updateRes = await kitchen.PutAsJsonAsync($"/api/v2/kitchen/menuitem/{veganItem!.Id}", new
        {
            Name = "Supă cremă de legume",
            Price = 13.00m,
            Currency = Currency.RON,
            Ingredients = new[] { Ingredient.Potato, Ingredient.Tomato },
            CustomAllergens = new[] { "Ghimbir" },
            DietaryTags = new[] { "Post", "Vegan" }
        });
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await updateRes.Content.ReadFromJsonAsync<UpdateMenuItemResponse>();
        updated!.CustomAllergens.Should().Equal("Ghimbir");
        updated.DietaryTags.Should().Equal(DietaryTags.Post, DietaryTags.Vegan);

        // Filter catalog by dietaryTag
        var filteredRes = await student.GetAsync("/api/v2/student/menuitem?dietaryTag=Post");
        filteredRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var filtered = await filteredRes.Content.ReadFromJsonAsync<List<GetMenuItemsResponse>>();
        filtered.Should().ContainSingle(i => i.Id == veganItem.Id);
        filtered!.Should().NotContain(i => i.Id == burger!.Id);

        // Add to daily menu and check GET /api/v2/menus/{date}
        var menuDate = DateOnly.FromDateTime(DateTime.Now.Date.AddDays(3));
        var menuRes = await kitchen.PostAsJsonAsync("/api/v2/kitchen/dailymenus", new { Date = menuDate });
        var menu = await menuRes.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();
        await kitchen.PostAsJsonAsync($"/api/v2/kitchen/dailymenus/{menu!.Id}/menuitems", new { MenuItemId = veganItem.Id });

        var byDateRes = await student.GetAsync($"/api/v2/menus/{menuDate:yyyy-MM-dd}");
        byDateRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var byDate = await byDateRes.Content.ReadFromJsonAsync<GetDailyMenuByDateResponse>();
        byDate!.Items.Should().ContainSingle(i =>
            i.Id == veganItem.Id &&
            i.DietaryTags!.Contains(DietaryTags.Post) &&
            i.CustomAllergens!.Contains("Ghimbir"));
    }
}
