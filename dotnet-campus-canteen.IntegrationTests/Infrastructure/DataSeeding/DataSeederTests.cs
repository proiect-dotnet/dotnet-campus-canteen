using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Infrastructure.DataSeeding;

public class DataSeederTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly CampusCanteenDbContext _context;
    private readonly DataSeeder _seeder;

    public DataSeederTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new CampusCanteenDbContext(options);
        _context.Database.EnsureCreated();
        _seeder = new DataSeeder();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Given_DefaultOptions_When_SeedAsync_Then_PopulatesRequestedCounts()
    {
        // Act
        await _seeder.SeedAsync(_context, new DataSeederOptions { Seed = 100 });

        // Assert
        var students = await _context.Students.ToListAsync();
        var menuItems = await _context.MenuItems.ToListAsync();
        var dailyMenus = await _context.DailyMenus.ToListAsync();
        var orders = await _context.Orders.ToListAsync();
        var stocks = await _context.Stocks.ToListAsync();

        students.Should().HaveCount(25);
        menuItems.Should().HaveCount(12);
        dailyMenus.Should().HaveCount(7);
        orders.Should().HaveCount(30);
        stocks.Should().HaveCount(Enum.GetValues<Ingredient>().Length);
    }

    [Fact]
    public async Task Given_SeededMenuItems_When_Inspected_Then_AllPricedInRon()
    {
        // Act
        await _seeder.SeedAsync(_context, new DataSeederOptions { Seed = 100 });

        // Assert: RON is the canonical default currency for seeded catalogue items.
        var menuItems = await _context.MenuItems.ToListAsync();
        menuItems.Should().NotBeEmpty();
        menuItems.Should().OnlyContain(m => m.Price.Currency == dotnet_campus_canteen.Domain.MenuItems.Currency.RON);
    }

    [Fact]
    public async Task Given_CustomOptions_When_SeedAsync_Then_RespectsConfiguredCounts()
    {
        // Arrange
        var customOptions = new DataSeederOptions
        {
            StudentCount = 10,
            MenuItemCount = 6,
            DailyMenuCount = 3,
            OrderCount = 15,
            Seed = 42
        };

        // Act
        await _seeder.SeedAsync(_context, customOptions);

        // Assert
        (await _context.Students.CountAsync()).Should().Be(10);
        (await _context.MenuItems.CountAsync()).Should().Be(6);
        (await _context.DailyMenus.CountAsync()).Should().Be(3);
        (await _context.Orders.CountAsync()).Should().Be(15);
    }

    [Fact]
    public async Task Given_DeterministicSeed_When_SeedAsync_Twice_Then_ProducesIdenticalOutputs()
    {
        // Arrange
        var options = new DataSeederOptions
        {
            StudentCount = 5,
            MenuItemCount = 5,
            DailyMenuCount = 2,
            OrderCount = 5,
            Seed = 12345
        };

        await _seeder.SeedAsync(_context, options);
        var students1 = await _context.Students.OrderBy(s => s.FirstName).ToListAsync();
        var items1 = await _context.MenuItems.OrderBy(m => m.Name).ToListAsync();

        // Second db
        using var conn2 = new SqliteConnection("Data Source=:memory:");
        conn2.Open();
        var dbOpts2 = new DbContextOptionsBuilder<CampusCanteenDbContext>().UseSqlite(conn2).Options;
        using var ctx2 = new CampusCanteenDbContext(dbOpts2);
        ctx2.Database.EnsureCreated();

        await _seeder.SeedAsync(ctx2, options);
        var students2 = await ctx2.Students.OrderBy(s => s.FirstName).ToListAsync();
        var items2 = await ctx2.MenuItems.OrderBy(m => m.Name).ToListAsync();

        // Assert
        students1.Select(s => s.FirstName).Should().Equal(students2.Select(s => s.FirstName));
        students1.Select(s => s.LastName).Should().Equal(students2.Select(s => s.LastName));
        items1.Select(m => m.Name).Should().Equal(items2.Select(m => m.Name));
        items1.Select(m => m.Price.Value).Should().Equal(items2.Select(m => m.Price.Value));
    }

    [Fact]
    public async Task Given_SeededOrders_When_Inspected_Then_AllDomainInvariantsArePreserved()
    {
        // Act
        await _seeder.SeedAsync(_context, new DataSeederOptions { OrderCount = 20, Seed = 777 });

        var orders = await _context.Orders.ToListAsync();
        var menuItems = (await _context.MenuItems.ToListAsync()).ToDictionary(m => m.Id);

        orders.Should().NotBeEmpty();

        foreach (var order in orders)
        {
            // Invariant: StudentId is not empty
            order.StudentId.Should().NotBe(Guid.Empty);

            // Invariant: PickupWindow duration is exactly 15 minutes
            (order.PickupWindow.End - order.PickupWindow.Start).Should().Be(TimeSpan.FromMinutes(15));
            order.PickupWindow.End.Should().BeAfter(order.PickupWindow.Start);

            // Invariant: Order has lines
            order.Lines.Should().NotBeEmpty();

            // Invariant: No duplicate MenuItemId in order lines
            order.Lines.Select(l => l.MenuItemId).Distinct().Count().Should().Be(order.Lines.Count);

            // Invariant: Each line quantity > 0 and currency matches
            var orderCurrency = order.Lines[0].UnitPrice.Currency;
            foreach (var line in order.Lines)
            {
                line.Quantity.Should().BeGreaterThan(0);
                line.UnitPrice.Currency.Should().Be(orderCurrency);
                menuItems.Should().ContainKey(line.MenuItemId);
            }
        }
    }

    [Fact]
    public async Task Given_SeededStudents_When_Inspected_Then_OrderHistoryMatchesAssignedOrders()
    {
        // Act
        await _seeder.SeedAsync(_context, new DataSeederOptions { StudentCount = 10, OrderCount = 20, Seed = 999 });

        var students = await _context.Students.ToListAsync();
        var orders = await _context.Orders.ToListAsync();

        foreach (var student in students)
        {
            student.FirstName.Should().NotBeNullOrWhiteSpace();
            student.LastName.Should().NotBeNullOrWhiteSpace();
            student.PhoneNumber.Should().NotBeNullOrWhiteSpace();

            var expectedOrders = orders.Where(o => o.StudentId == student.Id).Select(o => o.Id).ToList();
            student.OrderHistory.Should().BeEquivalentTo(expectedOrders);
        }
    }

    [Fact]
    public async Task Given_SeededDailyMenus_When_Inspected_Then_AllDatesAreTodayOrFutureAndItemsExist()
    {
        // Act
        await _seeder.SeedAsync(_context, new DataSeederOptions { DailyMenuCount = 5, Seed = 333 });

        var dailyMenus = await _context.DailyMenus.ToListAsync();
        var menuItemIds = (await _context.MenuItems.Select(m => m.Id).ToListAsync()).ToHashSet();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        dailyMenus.Should().HaveCount(5);
        foreach (var menu in dailyMenus)
        {
            menu.MenuDate.Should().BeOnOrAfter(today);
            menu.MenuItemIds.Should().NotBeEmpty();
            // All menu item IDs should exist in MenuItems
            menu.MenuItemIds.Should().OnlyContain(id => menuItemIds.Contains(id));
        }
    }

    [Fact]
    public async Task Given_SeededStocks_When_Inspected_Then_All12IngredientsExistWithAdequateStock()
    {
        // Act
        await _seeder.SeedAsync(_context, new DataSeederOptions { Seed = 555 });

        var stocks = await _context.Stocks.ToListAsync();
        var expectedIngredients = Enum.GetValues<Ingredient>();

        stocks.Should().HaveCount(expectedIngredients.Length);
        foreach (var stock in stocks)
        {
            stock.Quantity.Should().BeGreaterThanOrEqualTo(250);
            stock.Price.Should().BeGreaterThan(0m);
        }
    }
}
