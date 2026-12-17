using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Reports.GetDailyReport;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Reports;

public sealed class GetDailyReportHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly CampusCanteenDbContext _db;

    public GetDailyReportHandlerTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new CampusCanteenDbContext(options);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Given_OrdersOnSpecificDate_When_GeneratingReport_Then_CalculatesAggregatesCorrectly()
    {
        // Arrange
        var student = Student.Create(Guid.NewGuid(), "Ion", "Pop", "0722111222").Value;
        var menuItem1 = MenuItem.Create(Guid.NewGuid(), new Price(10m, Currency.USD), "Burger", ingredients: [Ingredient.Bun]).Value;
        var menuItem2 = MenuItem.Create(Guid.NewGuid(), new Price(5m, Currency.USD), "Fries", ingredients: [Ingredient.Potato]).Value;

        await _db.Students.AddAsync(student);
        await _db.MenuItems.AddRangeAsync(menuItem1, menuItem2);

        var targetDate = new DateOnly(2026, 11, 3);
        var targetStart = new DateTime(2026, 11, 3, 12, 0, 0);

        // Order 1: PickedUp, 2 Burgers (20 USD)
        var line1 = OrderLine.Create(Guid.NewGuid(), menuItem1.Id, 2, menuItem1.Price).Value;
        var window1 = PickupWindow.Create(targetStart, targetStart.AddMinutes(15)).Value;
        var order1 = Order.Create(Guid.NewGuid(), student.Id, window1, [line1]).Value;
        order1.MarkPickedUp();

        // Order 2: Placed, 1 Burger + 1 Fries (15 USD)
        var line2A = OrderLine.Create(Guid.NewGuid(), menuItem1.Id, 1, menuItem1.Price).Value;
        var line2B = OrderLine.Create(Guid.NewGuid(), menuItem2.Id, 1, menuItem2.Price).Value;
        var window2 = PickupWindow.Create(targetStart.AddMinutes(15), targetStart.AddMinutes(30)).Value;
        var order2 = Order.Create(Guid.NewGuid(), student.Id, window2, [line2A, line2B]).Value;

        // Order 3: Cancelled, 1 Fries (5 USD) - should not count towards revenue or items sold
        var line3 = OrderLine.Create(Guid.NewGuid(), menuItem2.Id, 1, menuItem2.Price).Value;
        var window3 = PickupWindow.Create(targetStart.AddMinutes(30), targetStart.AddMinutes(45)).Value;
        var order3 = Order.Create(Guid.NewGuid(), student.Id, window3, [line3]).Value;
        order3.Cancel();

        // Order 4: NoShow, 1 Fries (5 USD)
        var line4 = OrderLine.Create(Guid.NewGuid(), menuItem2.Id, 1, menuItem2.Price).Value;
        var window4 = PickupWindow.Create(targetStart.AddMinutes(45), targetStart.AddHours(1)).Value;
        var order4 = Order.Create(Guid.NewGuid(), student.Id, window4, [line4]).Value;
        order4.MarkNoShow();

        // Order 5: Different date (2026-11-04) - should be ignored
        var otherDateStart = new DateTime(2026, 11, 4, 12, 0, 0);
        var line5 = OrderLine.Create(Guid.NewGuid(), menuItem1.Id, 1, menuItem1.Price).Value;
        var window5 = PickupWindow.Create(otherDateStart, otherDateStart.AddMinutes(15)).Value;
        var order5 = Order.Create(Guid.NewGuid(), student.Id, window5, [line5]).Value;

        await _db.Orders.AddRangeAsync(order1, order2, order3, order4, order5);
        await _db.SaveChangesAsync();

        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero));
        var handler = new GetDailyReportHandler(new SqliteOrderRepository(_db), new SqliteMenuItemRepository(_db), TestCanteenClock.Over(clock), NullLogger<GetDailyReportHandler>.Instance);

        // Act
        var result = await handler.HandleAsync(new GetDailyReportQuery(targetDate));

        // Assert
        result.IsSuccess.Should().BeTrue();
        var report = result.Value;
        report.Date.Should().Be(targetDate);
        report.TotalOrders.Should().Be(4);
        report.PlacedOrdersCount.Should().Be(1);
        report.PickedUpOrdersCount.Should().Be(1);
        report.CancelledOrdersCount.Should().Be(1);
        report.NoShowOrdersCount.Should().Be(1);

        // Revenue: Order 1 (20) + Order 2 (15) + Order 4 (5) = 40 USD (Order 3 is cancelled)
        report.TotalRevenue.Should().Be(40m);
        report.Currency.Should().Be(Currency.USD);

        // Items sold:
        // Burger: Order 1 (2) + Order 2 (1) = 3 portions, 30 USD
        // Fries: Order 2 (1) + Order 4 (1) = 2 portions, 10 USD
        report.ItemsSold.Should().HaveCount(2);

        var burgerSales = report.ItemsSold.Single(i => i.MenuItemId == menuItem1.Id);
        burgerSales.Name.Should().Be("Burger");
        burgerSales.PortionsSold.Should().Be(3);
        burgerSales.Revenue.Should().Be(30m);

        var friesSales = report.ItemsSold.Single(i => i.MenuItemId == menuItem2.Id);
        friesSales.Name.Should().Be("Fries");
        friesSales.PortionsSold.Should().Be(2);
        friesSales.Revenue.Should().Be(10m);
    }

    [Fact]
    public async Task Given_AwaitingPaymentCardOrder_When_GeneratingReport_Then_ContributesZeroRevenueUntilConfirmed()
    {
        // Arrange
        var student = Student.Create(Guid.NewGuid(), "Ion", "Pop", "0722111222").Value;
        var menuItem = MenuItem.Create(Guid.NewGuid(), new Price(10m, Currency.USD), "Burger", ingredients: [Ingredient.Bun]).Value;
        await _db.Students.AddAsync(student);
        await _db.MenuItems.AddAsync(menuItem);

        var targetDate = new DateOnly(2026, 11, 3);
        var targetStart = new DateTime(2026, 11, 3, 12, 0, 0);

        // A card order left AwaitingPayment (unpaid) â€” must NOT count towards revenue.
        var line = OrderLine.Create(Guid.NewGuid(), menuItem.Id, 2, menuItem.Price).Value;
        var window = PickupWindow.Create(targetStart, targetStart.AddMinutes(15)).Value;
        var order = Order.Create(Guid.NewGuid(), student.Id, window, [line], PaymentMethod.Card).Value;
        order.Status.Should().Be(OrderStatus.AwaitingPayment);

        await _db.Orders.AddAsync(order);
        await _db.SaveChangesAsync();

        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero));
        var handler = new GetDailyReportHandler(new SqliteOrderRepository(_db), new SqliteMenuItemRepository(_db), TestCanteenClock.Over(clock), NullLogger<GetDailyReportHandler>.Instance);

        // Act â€” before payment confirmation.
        var before = await handler.HandleAsync(new GetDailyReportQuery(targetDate));

        // Assert â€” the AwaitingPayment order is counted in TotalOrders but not in revenue/items.
        before.IsSuccess.Should().BeTrue();
        before.Value.TotalOrders.Should().Be(1);
        before.Value.TotalRevenue.Should().Be(0m);
        before.Value.ItemsSold.Should().BeEmpty();

        // Confirm payment: the order becomes Placed and now realizes revenue.
        order.ConfirmPayment();
        await _db.SaveChangesAsync();

        var after = await handler.HandleAsync(new GetDailyReportQuery(targetDate));

        after.IsSuccess.Should().BeTrue();
        after.Value.TotalRevenue.Should().Be(20m);
        after.Value.ItemsSold.Should().ContainSingle(i => i.MenuItemId == menuItem.Id && i.PortionsSold == 2);
    }

    [Fact]
    public async Task Given_NoDateProvided_When_GeneratingReport_Then_DefaultsToTimeProviderToday()
    {
        // Arrange
        var today = new DateOnly(2026, 11, 5);
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 5, 14, 0, 0, TimeSpan.Zero));
        var handler = new GetDailyReportHandler(new SqliteOrderRepository(_db), new SqliteMenuItemRepository(_db), TestCanteenClock.Over(clock), NullLogger<GetDailyReportHandler>.Instance);

        // Act
        var result = await handler.HandleAsync(new GetDailyReportQuery(null));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Date.Should().Be(today);
        result.Value.TotalOrders.Should().Be(0);
        result.Value.TotalRevenue.Should().Be(0m);
        result.Value.ItemsSold.Should().BeEmpty();
    }
}
