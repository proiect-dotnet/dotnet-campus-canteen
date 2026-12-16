using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure.DataSeeding;

public class DataSeeder : IDataSeeder
{
    // Seed stock quantity range per ingredient (inclusive lower, exclusive upper).
    private const int MinSeedStockQuantity = 250;
    private const int MaxSeedStockQuantityExclusive = 600;

    // Seed ingredient price: random in [PriceBase, PriceBase + PriceSpan) RON, rounded to PriceDecimals.
    private const double SeedPriceBase = 1.0;
    private const double SeedPriceSpan = 5.0;
    private const int SeedPriceDecimals = 2;

    // Items per daily menu: random in [MinMenuItemsPerDay, MaxMenuItemsPerDayExclusive) => 4-8 inclusive.
    private const int MinMenuItemsPerDay = 4;
    private const int MaxMenuItemsPerDayExclusive = 9;

    // Number of distinct days for which pickup slots are generated.
    private const int MaxSeedSlotDays = 3;

    // Per-slot crowding cap in seed data (keeps generated orders below the slot limit).
    private const int MaxOrdersPerSeedSlot = 8;

    // Lines per order: random in [MinOrderLines, MaxOrderLinesExclusive) => 1-3 inclusive.
    private const int MinOrderLines = 1;
    private const int MaxOrderLinesExclusive = 4;

    // Quantity per order line: random in [MinLineQuantity, MaxLineQuantityExclusive) => 1-2 inclusive.
    private const int MinLineQuantity = 1;
    private const int MaxLineQuantityExclusive = 3;

    // Chance that a line removes a random ingredient: IngredientRemovalChancePercent out of PercentageDenominator.
    private const int PercentageDenominator = 100;
    private const int IngredientRemovalChancePercent = 15;

    // Cumulative status thresholds over a roll in [0, PercentageDenominator):
    // roll < PickedUpThreshold => PickedUp (0-19, 20%);
    // PickedUpThreshold..CancelledThreshold => Cancelled (20-24, 5%);
    // CancelledThreshold..NoShowThreshold => NoShow (25-29, 5%); otherwise left as placed.
    private const int PickedUpThreshold = 20;
    private const int CancelledThreshold = 25;
    private const int NoShowStatusThreshold = 30;

    // Default canteen service hours used when DataSeederOptions does not override them.
    private static readonly int[] DefaultLunchHours = [11, 12, 13];
    private static readonly int[] DefaultDinnerHours = [17, 18];
    private static readonly int[] DefaultSlotMinutes = [0, 15, 30, 45];

    private static readonly (string Name, string Description, decimal Price, Ingredient[] Ingredients, string Slug, string[] DietaryTags)[] CatalogTemplates =
    [
        ("Burger clasic cu brânză", "Chiftea de vită suculentă cu cașcaval topit, salată, roșii și ketchup într-o chiflă pufoasă.", 7.50m, [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese, Ingredient.Lettuce, Ingredient.Tomato, Ingredient.Ketchup], "cheeseburger", []),
        ("Burger dublu de vită", "Două chiftele consistente de vită, cașcaval dublu și maioneză într-o chiflă prăjită.", 10.50m, [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.BeefPatty, Ingredient.Cheese, Ingredient.Mayo], "double-beef-burger", []),
        ("Burger crocant cu pui", "Piept de pui fraged cu salată crocantă și maioneză cremoasă într-o chiflă.", 8.25m, [Ingredient.Bun, Ingredient.Chicken, Ingredient.Lettuce, Ingredient.Mayo], "chicken-burger", [DietaryTags.DairyFree]),
        ("Sandviș club studențesc", "Sandviș în straturi cu pui, salată, roșii, cașcaval și maioneză pe felii de pâine.", 6.75m, [Ingredient.Bread, Ingredient.Chicken, Ingredient.Cheese, Ingredient.Lettuce, Ingredient.Tomato, Ingredient.Mayo], "club-sandwich", []),
        ("Sandviș cu ou și brânză", "Ou prăjit consistent cu cașcaval și ketchup pe pâine prăjită.", 5.25m, [Ingredient.Bread, Ingredient.Egg, Ingredient.Cheese, Ingredient.Ketchup], "egg-sandwich", []),
        ("Bol cu orez și pui la grătar", "Orez alb aburit cu piept de pui condimentat, ou și salată proaspătă.", 9.00m, [Ingredient.Rice, Ingredient.Chicken, Ingredient.Egg, Ingredient.Lettuce], "chicken-rice-bowl", [DietaryTags.DairyFree]),
        ("Orez prăjit de cantină", "Orez prăjit la wok cu ou, cuburi de cartof și ketchup.", 7.00m, [Ingredient.Rice, Ingredient.Egg, Ingredient.Potato, Ingredient.Ketchup], "fried-rice", [DietaryTags.Vegetarian, DietaryTags.DairyFree]),
        ("Cartofi prăjiți cu brânză", "Cartofi prăjiți aurii și crocanți cu cașcaval topit, ketchup și maioneză.", 4.50m, [Ingredient.Potato, Ingredient.Cheese, Ingredient.Ketchup, Ingredient.Mayo], "loaded-fries", [DietaryTags.Vegetarian]),
        ("Cartofi prăjiți clasici", "Cartofi prăjiți aurii și crocanți, sărați, serviți cu ketchup.", 3.50m, [Ingredient.Potato, Ingredient.Ketchup], "classic-fries", [DietaryTags.Post, DietaryTags.Vegan, DietaryTags.Vegetarian, DietaryTags.DairyFree]),
        ("Salată proaspătă de grădină", "Salată crocantă, roșii tăiate cubulețe, cașcaval ras și dressing cu maioneză.", 5.50m, [Ingredient.Lettuce, Ingredient.Tomato, Ingredient.Cheese, Ingredient.Mayo], "garden-salad", [DietaryTags.Vegetarian]),
        ("Wrap cu pui și roșii", "Pui la grătar, felii de roșii coapte, salată și maioneză învelite în lipie.", 7.75m, [Ingredient.Bread, Ingredient.Chicken, Ingredient.Tomato, Ingredient.Lettuce, Ingredient.Mayo], "chicken-wrap", [DietaryTags.DairyFree]),
        ("Cartofi wedges cu brânză", "Felii de cartof coapte și condimentate, stropite cu cașcaval cald topit.", 4.75m, [Ingredient.Potato, Ingredient.Cheese], "potato-wedges", [DietaryTags.Vegetarian]),
        ("Bol proteic energizant", "Porție dublă de pui și ouă peste orez condimentat cu salată.", 11.00m, [Ingredient.Rice, Ingredient.Chicken, Ingredient.Egg, Ingredient.Egg, Ingredient.Lettuce], "protein-bowl", [DietaryTags.DairyFree]),
        ("Mic dejun cu ou și orez", "Orez aburit servit cu două ouă ochiuri și ketchup.", 5.75m, [Ingredient.Rice, Ingredient.Egg, Ingredient.Egg, Ingredient.Ketchup], "egg-rice", [DietaryTags.Vegetarian, DietaryTags.DairyFree])
    ];

    private static readonly string[] FirstNames =
    [
        "Alex", "Jordan", "Taylor", "Morgan", "Sam", "Chris", "Emma", "Liam", "Olivia", "Noah",
        "Sophia", "Lucas", "Isabella", "Mason", "Mia", "Ethan", "Harper", "Evelyn", "Logan", "Abigail",
        "Alexander", "Emily", "Daniel", "Chloe", "Benjamin", "Ella", "Henry", "Aria", "Sebastian", "Grace"
    ];

    private static readonly string[] LastNames =
    [
        "Smith", "Johnson", "Williams", "Brown", "Jones", "Garcia", "Miller", "Davis", "Rodriguez", "Martinez",
        "Hernandez", "Lopez", "Gonzalez", "Wilson", "Anderson", "Thomas", "Taylor", "Moore", "Jackson", "Martin",
        "Lee", "Perez", "Thompson", "White", "Harris", "Sanchez", "Clark", "Ramirez", "Lewis", "Robinson"
    ];

    public async Task SeedAsync(CampusCanteenDbContext db, DataSeederOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new DataSeederOptions();
        var random = options.Seed.HasValue ? new Random(options.Seed.Value) : new Random();

        // 1. Seed Stocks
        var existingStocks = await db.Stocks.ToListAsync(cancellationToken);
        var existingMap = existingStocks.ToDictionary(s => s.Ingredient);

        foreach (Ingredient ing in Enum.GetValues<Ingredient>())
        {
            if (existingMap.TryGetValue(ing, out var stock))
            {
                stock.Quantity = Math.Max(stock.Quantity, random.Next(MinSeedStockQuantity, MaxSeedStockQuantityExclusive));
            }
            else
            {
                db.Stocks.Add(new StockItem
                {
                    Ingredient = ing,
                    Quantity = random.Next(MinSeedStockQuantity, MaxSeedStockQuantityExclusive),
                    Price = Math.Round((decimal)(random.NextDouble() * SeedPriceSpan + SeedPriceBase), SeedPriceDecimals)
                });
            }
        }

        // 2. Seed MenuItems
        var menuItems = new List<MenuItem>();
        for (int i = 0; i < options.MenuItemCount; i++)
        {
            var template = CatalogTemplates[i % CatalogTemplates.Length];
            var name = i < CatalogTemplates.Length ? template.Name : $"{template.Name} #{i + 1}";
            var price = new Price(template.Price, Currency.RON);
            var imgUrl = $"https://images.campus-canteen.local/menu/{template.Slug}.jpg";

            var itemResult = MenuItem.Create(
                id: Guid.NewGuid(),
                price: price,
                name: name,
                imgUrl: imgUrl,
                description: template.Description,
                ingredients: template.Ingredients,
                dietaryTags: template.DietaryTags
            );

            if (itemResult.IsSuccess)
            {
                menuItems.Add(itemResult.Value);
            }
        }
        db.MenuItems.AddRange(menuItems);

        // 3. Seed DailyMenus
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dailyMenus = new List<DailyMenu>();

        for (int i = 0; i < options.DailyMenuCount; i++)
        {
            var menuDate = today.AddDays(i);
            var dailyMenuResult = DailyMenu.Create(Guid.NewGuid(), menuDate, today);
            if (dailyMenuResult.IsFailure) continue;

            var dailyMenu = dailyMenuResult.Value;
            // Pick a randomized subset of menu items (between 4 and 8, or all if fewer)
            int itemsToPick = Math.Min(menuItems.Count, Math.Max(1, random.Next(MinMenuItemsPerDay, MaxMenuItemsPerDayExclusive)));
            var shuffledItems = menuItems.OrderBy(_ => random.Next()).Take(itemsToPick).ToList();

            foreach (var item in shuffledItems)
            {
                dailyMenu.AddMenuItem(item.Id);
            }

            dailyMenus.Add(dailyMenu);
        }
        db.DailyMenus.AddRange(dailyMenus);

        // 4. Seed Students
        var students = new List<Student>();
        for (int i = 0; i < options.StudentCount; i++)
        {
            var firstName = FirstNames[random.Next(FirstNames.Length)];
            var lastName = LastNames[random.Next(LastNames.Length)];
            var phone = $"+1-555-{random.Next(100, 999):D3}-{random.Next(1000, 9999):D4}";

            var studentResult = Student.Create(Guid.NewGuid(), firstName, lastName, phone);
            if (studentResult.IsSuccess)
            {
                students.Add(studentResult.Value);
            }
        }
        db.Students.AddRange(students);

        // 5. Seed Orders
        var orders = new List<Order>();
        if (students.Count > 0 && menuItems.Count > 0)
        {
            // Available 15-minute pickup slots across the daily menu dates
            var slots = new List<PickupWindow>();
            // Service hours come from configuration via DataSeederOptions; fall back to the canteen defaults.
            int[] lunchHours = options.LunchHours ?? DefaultLunchHours;
            int[] dinnerHours = options.DinnerHours ?? DefaultDinnerHours;
            int[] minutes = options.SlotMinutes ?? DefaultSlotMinutes;
            for (int d = 0; d < Math.Max(1, Math.Min(MaxSeedSlotDays, options.DailyMenuCount)); d++)
            {
                var targetDate = today.AddDays(d);

                foreach (var h in lunchHours.Concat(dinnerHours))
                {
                    foreach (var m in minutes)
                    {
                        var start = targetDate.ToDateTime(new TimeOnly(h, m), DateTimeKind.Utc);
                        var windowResult = PickupWindow.Create(start, start.AddMinutes(PickupWindowAvailabilityService.WindowDurationMinutes));
                        if (windowResult.IsSuccess)
                        {
                            slots.Add(windowResult.Value);
                        }
                    }
                }
            }

            var slotUsage = new Dictionary<PickupWindow, int>();

            for (int i = 0; i < options.OrderCount; i++)
            {
                var student = students[random.Next(students.Count)];

                // Pick an available slot that is not too crowded (max 8 per slot in seed data)
                var availableSlots = slots.Where(s => !slotUsage.TryGetValue(s, out int count) || count < MaxOrdersPerSeedSlot).ToList();
                if (availableSlots.Count == 0)
                {
                    availableSlots = slots;
                }
                var selectedSlot = availableSlots[random.Next(availableSlots.Count)];
                slotUsage[selectedSlot] = slotUsage.GetValueOrDefault(selectedSlot, 0) + 1;

                // Pick 1 to 3 distinct menu items
                int lineCount = Math.Min(menuItems.Count, random.Next(MinOrderLines, MaxOrderLinesExclusive));
                var selectedItems = menuItems.OrderBy(_ => random.Next()).Take(lineCount).ToList();

                var orderLines = new List<OrderLine>();
                foreach (var item in selectedItems)
                {
                    int quantity = random.Next(MinLineQuantity, MaxLineQuantityExclusive);
                    List<Ingredient>? removed = null;
                    if (item.Ingredients.Count > 0 && random.Next(PercentageDenominator) < IngredientRemovalChancePercent)
                    {
                        var ingList = item.Ingredients.ToList();
                        removed = [ingList[random.Next(ingList.Count)]];
                    }

                    var lineResult = OrderLine.Create(Guid.NewGuid(), item.Id, quantity, item.Price, removed);
                    if (lineResult.IsSuccess)
                    {
                        orderLines.Add(lineResult.Value);
                    }
                }

                if (orderLines.Count == 0) continue;

                var orderResult = Order.Create(Guid.NewGuid(), student.Id, selectedSlot, orderLines);
                if (orderResult.IsFailure) continue;

                var order = orderResult.Value;
                student.AddOrder(order.Id);

                // Distribute status using a single roll in [0, PercentageDenominator) with cumulative thresholds.
                int roll = random.Next(PercentageDenominator);
                if (roll < PickedUpThreshold)
                {
                    order.MarkPickedUp();
                }
                else if (roll < CancelledThreshold)
                {
                    order.Cancel();
                }
                else if (roll < NoShowStatusThreshold)
                {
                    // Record the no-show at the moment it happens (as the kitchen endpoint does),
                    // so the derived last-minute offer has a real anchor and opens its 60-minute
                    // window from now. Leaving NoShowAt null falls back to the pickup window end
                    // treated as UTC, which for seeded future/past slots yields offers that are
                    // never live and so never appear in the student's "missed offers" section.
                    order.MarkNoShow(DateTime.UtcNow);
                }

                orders.Add(order);
            }

            db.Orders.AddRange(orders);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
