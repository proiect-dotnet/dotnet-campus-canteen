using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;
using dotnet_campus_canteen.Features.Stocks.GetStocks;
using dotnet_campus_canteen.Features.Stocks.UpdateStockCount;
using dotnet_campus_canteen.Infrastructure;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Infrastructure;

public class StockAndIngredientOrderingTests : IDisposable
{
  // Fixed to 09:00 so tests pass regardless of when they run (order cutoff is 10:00)
  private static readonly TimeProvider BeforeCutoff = new FixedTimeProvider(TimeSpan.FromHours(9));
  private readonly SqliteConnection _connection;
  private readonly CampusCanteenDbContext _context;
  private readonly SqliteStockRepository _stockRepo;
  private readonly SqliteMenuItemRepository _menuItemRepo;
  private readonly SqliteStudentRepository _studentRepo;
  private readonly SqliteOrderRepository _orderRepo;
  private readonly SqlitePaymentRepository _paymentRepo;
  private readonly dotnet_campus_canteen.Infrastructure.Payments.FakePaymentProvider _paymentProvider = new();

  public StockAndIngredientOrderingTests()
  {
    _connection = new SqliteConnection("Data Source=:memory:");
    _connection.Open();

    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(_connection)
      .Options;

    _context = new CampusCanteenDbContext(options);
    _context.Database.EnsureCreated();

    _stockRepo = new SqliteStockRepository(_context);
    _menuItemRepo = new SqliteMenuItemRepository(_context);
    _studentRepo = new SqliteStudentRepository(_context);
    _orderRepo = new SqliteOrderRepository(_context);
    _paymentRepo = new SqlitePaymentRepository(_context);
  }

  public void Dispose()
  {
    _context.Dispose();
    _connection.Dispose();
  }

  [Fact]
  public async Task Given_ValidQuantity_When_KitchenUpdatesStockCount_Then_StockIsUpdatedSuccessfully()
  {
    // Arrange
    var handler = new UpdateStockCountHandler(_stockRepo, NullLogger<UpdateStockCountHandler>.Instance);
    var command = new UpdateStockCountCommand(Ingredient.Tomato, 85);

    // Act
    var result = await handler.HandleAsync(command);

    // Assert
    result.IsSuccess.Should().BeTrue();
    result.Value.Ingredient.Should().Be(Ingredient.Tomato);
    result.Value.Quantity.Should().Be(85);
    (await _stockRepo.GetStockAsync(Ingredient.Tomato)).Should().Be(85);
  }

  [Fact]
  public async Task Given_NegativeQuantity_When_KitchenUpdatesStockCount_Then_FailsWithInvalidStockQuantity()
  {
    // Arrange
    var handler = new UpdateStockCountHandler(_stockRepo, NullLogger<UpdateStockCountHandler>.Instance);
    var command = new UpdateStockCountCommand(Ingredient.Tomato, -5);

    // Act
    var result = await handler.HandleAsync(command);

    // Assert
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidStockQuantity");
  }

  [Fact]
  public async Task Given_MenuItemWithIngredients_When_OrderPlaced_Then_IngredientsAreSubtractedFromStock()
  {
    // Arrange
    var student = Student.Create(Guid.NewGuid(), "Alice", "Smith", "1234567890").Value;
    await _studentRepo.AddAsync(student);

    var burger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(10.00m, Currency.USD),
      "Cheeseburger",
      "https://example.com/burger.jpg",
      "Burger with cheese and patty",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]
    ).Value;
    await _menuItemRepo.AddAsync(burger);

    await _stockRepo.SetStockAsync(Ingredient.Bun, 10);
    await _stockRepo.SetStockAsync(Ingredient.BeefPatty, 10);
    await _stockRepo.SetStockAsync(Ingredient.Cheese, 10);

    var handler = new CreateOrderHandler(
      _orderRepo,
      _studentRepo,
      _menuItemRepo,
      _stockRepo,
      _paymentRepo,
      _paymentProvider,
      NullLogger<CreateOrderHandler>.Instance,

      BeforeCutoff
    );

    var now = DateTime.UtcNow;
    var command = new CreateOrderCommand(
      student.Id,
      new CreateOrderPickupWindowRequest(now.AddHours(1), now.AddHours(1).AddMinutes(15)),
      null,
      null,
      [new CreateOrderLineRequest(burger.Id, 2)]
    );

    // Act
    var result = await handler.HandleAsync(command);

    // Assert
    result.IsSuccess.Should().BeTrue();
    // 2 burgers = 2 buns, 2 beef patties, 2 cheese
    (await _stockRepo.GetStockAsync(Ingredient.Bun)).Should().Be(8);
    (await _stockRepo.GetStockAsync(Ingredient.BeefPatty)).Should().Be(8);
    (await _stockRepo.GetStockAsync(Ingredient.Cheese)).Should().Be(8);
  }

  [Fact]
  public async Task Given_InsufficientStock_When_OrderPlaced_Then_FailsWithInsufficientStock_And_StockIsNotDeducted()
  {
    // Arrange
    var student = Student.Create(Guid.NewGuid(), "Bob", "Jones", "1234567891").Value;
    await _studentRepo.AddAsync(student);

    var burger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(10.00m, Currency.USD),
      "Cheeseburger",
      "https://example.com/burger.jpg",
      "Burger with cheese and patty",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]
    ).Value;
    await _menuItemRepo.AddAsync(burger);

    await _stockRepo.SetStockAsync(Ingredient.Bun, 10);
    await _stockRepo.SetStockAsync(Ingredient.BeefPatty, 1); // Only 1 beef patty!
    await _stockRepo.SetStockAsync(Ingredient.Cheese, 10);

    var handler = new CreateOrderHandler(
      _orderRepo,
      _studentRepo,
      _menuItemRepo,
      _stockRepo,
      _paymentRepo,
      _paymentProvider,
      NullLogger<CreateOrderHandler>.Instance,

      BeforeCutoff
    );

    var now = DateTime.UtcNow;
    var command = new CreateOrderCommand(
      student.Id,
      new CreateOrderPickupWindowRequest(now.AddHours(1), now.AddHours(1).AddMinutes(15)),
      null,
      null,
      [new CreateOrderLineRequest(burger.Id, 2)] // Requires 2 patties!
    );

    // Act
    var result = await handler.HandleAsync(command);

    // Assert
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InsufficientStock");
    // Stocks should remain unchanged
    (await _stockRepo.GetStockAsync(Ingredient.Bun)).Should().Be(10);
    (await _stockRepo.GetStockAsync(Ingredient.BeefPatty)).Should().Be(1);
    (await _stockRepo.GetStockAsync(Ingredient.Cheese)).Should().Be(10);
  }

  [Fact]
  public async Task Given_OrderWithRemovedIngredients_When_OrderPlaced_Then_RemovedIngredientsAreNotDeductedFromStock()
  {
    // Arrange
    var student = Student.Create(Guid.NewGuid(), "Charlie", "Brown", "1234567892").Value;
    await _studentRepo.AddAsync(student);

    var burger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(10.00m, Currency.USD),
      "Cheeseburger",
      "https://example.com/burger.jpg",
      "Burger with cheese and patty",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese, Ingredient.Mayo]
    ).Value;
    await _menuItemRepo.AddAsync(burger);

    await _stockRepo.SetStockAsync(Ingredient.Bun, 10);
    await _stockRepo.SetStockAsync(Ingredient.BeefPatty, 10);
    await _stockRepo.SetStockAsync(Ingredient.Cheese, 10);
    await _stockRepo.SetStockAsync(Ingredient.Mayo, 10);

    var handler = new CreateOrderHandler(
      _orderRepo,
      _studentRepo,
      _menuItemRepo,
      _stockRepo,
      _paymentRepo,
      _paymentProvider,
      NullLogger<CreateOrderHandler>.Instance,

      BeforeCutoff
    );

    var now = DateTime.UtcNow;
    // Student orders 2 burgers, but removes Mayo and Cheese
    var command = new CreateOrderCommand(
      student.Id,
      new CreateOrderPickupWindowRequest(now.AddHours(1), now.AddHours(1).AddMinutes(15)),
      null,
      null,
      [new CreateOrderLineRequest(burger.Id, 2, [Ingredient.Mayo, Ingredient.Cheese])]
    );

    // Act
    var result = await handler.HandleAsync(command);

    // Assert
    result.IsSuccess.Should().BeTrue();
    // Bun and BeefPatty should be deducted (2 each)
    (await _stockRepo.GetStockAsync(Ingredient.Bun)).Should().Be(8);
    (await _stockRepo.GetStockAsync(Ingredient.BeefPatty)).Should().Be(8);
    // Mayo and Cheese were removed, so stock should remain at 10!
    (await _stockRepo.GetStockAsync(Ingredient.Mayo)).Should().Be(10);
    (await _stockRepo.GetStockAsync(Ingredient.Cheese)).Should().Be(10);
  }

  [Fact]
  public async Task Given_OrderWithIngredientNotInMenuItem_When_OrderPlaced_Then_FailsWithInvalidRemovedIngredient()
  {
    // Arrange
    var student = Student.Create(Guid.NewGuid(), "David", "Miller", "1234567893").Value;
    await _studentRepo.AddAsync(student);

    var burger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(10.00m, Currency.USD),
      "Cheeseburger",
      "https://example.com/burger.jpg",
      "Burger with cheese and patty",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]
    ).Value;
    await _menuItemRepo.AddAsync(burger);

    var handler = new CreateOrderHandler(
      _orderRepo,
      _studentRepo,
      _menuItemRepo,
      _stockRepo,
      _paymentRepo,
      _paymentProvider,
      NullLogger<CreateOrderHandler>.Instance,

      BeforeCutoff
    );

    var now = DateTime.UtcNow;
    // Rice is NOT in Cheeseburger!
    var command = new CreateOrderCommand(
      student.Id,
      new CreateOrderPickupWindowRequest(now.AddHours(1), now.AddHours(1).AddMinutes(15)),
      null,
      null,
      [new CreateOrderLineRequest(burger.Id, 1, [Ingredient.Rice])]
    );

    // Act
    var result = await handler.HandleAsync(command);

    // Assert
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidRemovedIngredient");
  }

  [Fact]
  public async Task Given_PlacedOrder_When_StudentRemovesIngredient_Then_OrderLineIsUpdated_And_StockIsRefunded()
  {
    // Arrange
    var student = Student.Create(Guid.NewGuid(), "Eve", "Davis", "1234567894").Value;
    await _studentRepo.AddAsync(student);

    var burger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(10.00m, Currency.USD),
      "Cheeseburger",
      "https://example.com/burger.jpg",
      "Burger with cheese and patty",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]
    ).Value;
    await _menuItemRepo.AddAsync(burger);

    await _stockRepo.SetStockAsync(Ingredient.Bun, 10);
    await _stockRepo.SetStockAsync(Ingredient.BeefPatty, 10);
    await _stockRepo.SetStockAsync(Ingredient.Cheese, 10);

    var createHandler = new CreateOrderHandler(
      _orderRepo,
      _studentRepo,
      _menuItemRepo,
      _stockRepo,
      _paymentRepo,
      _paymentProvider,
      NullLogger<CreateOrderHandler>.Instance,

      BeforeCutoff
    );

    var now = DateTime.UtcNow;
    var createCommand = new CreateOrderCommand(
      student.Id,
      new CreateOrderPickupWindowRequest(now.AddHours(1), now.AddHours(1).AddMinutes(15)),
      null,
      null,
      [new CreateOrderLineRequest(burger.Id, 1)]
    );

    var createResult = await createHandler.HandleAsync(createCommand);
    createResult.IsSuccess.Should().BeTrue();
    var orderId = createResult.Value.Id;

    // Stock for Cheese should be 9
    (await _stockRepo.GetStockAsync(Ingredient.Cheese)).Should().Be(9);

    var removeHandler = new RemoveIngredientFromOrderHandler(
      _orderRepo,
      _menuItemRepo,
      _stockRepo,
      NullLogger<RemoveIngredientFromOrderHandler>.Instance
    );

    var removeCommand = new RemoveIngredientFromOrderCommand(orderId, burger.Id, Ingredient.Cheese);

    // Act
    var removeResult = await removeHandler.HandleAsync(removeCommand);

    // Assert
    removeResult.IsSuccess.Should().BeTrue();
    removeResult.Value.RemovedIngredient.Should().Be(Ingredient.Cheese);
    removeResult.Value.RemovedIngredients.Should().Contain(Ingredient.Cheese);

    // Cheese stock should now be refunded back to 10!
    (await _stockRepo.GetStockAsync(Ingredient.Cheese)).Should().Be(10);

    var updatedOrder = await _orderRepo.GetByIdAsync(orderId);
    updatedOrder!.Lines[0].RemovedIngredients.Should().Contain(Ingredient.Cheese);
  }

  [Fact]
  public async Task Given_PlacedOrder_When_StudentRemovesIngredientNotInMenuItem_Then_FailsWithInvalidRemovedIngredient()
  {
    // Arrange
    var student = Student.Create(Guid.NewGuid(), "Frank", "White", "1234567895").Value;
    await _studentRepo.AddAsync(student);

    var burger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(10.00m, Currency.USD),
      "Cheeseburger",
      "https://example.com/burger.jpg",
      "Burger with cheese and patty",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]
    ).Value;
    await _menuItemRepo.AddAsync(burger);

    await _stockRepo.SetStockAsync(Ingredient.Bun, 10);
    await _stockRepo.SetStockAsync(Ingredient.BeefPatty, 10);
    await _stockRepo.SetStockAsync(Ingredient.Cheese, 10);

    var createHandler = new CreateOrderHandler(
      _orderRepo,
      _studentRepo,
      _menuItemRepo,
      _stockRepo,
      _paymentRepo,
      _paymentProvider,
      NullLogger<CreateOrderHandler>.Instance,

      BeforeCutoff
    );

    var now = DateTime.UtcNow;
    var createCommand = new CreateOrderCommand(
      student.Id,
      new CreateOrderPickupWindowRequest(now.AddHours(1), now.AddHours(1).AddMinutes(15)),
      null,
      null,
      [new CreateOrderLineRequest(burger.Id, 1)]
    );

    var createResult = await createHandler.HandleAsync(createCommand);
    var orderId = createResult.Value.Id;

    var removeHandler = new RemoveIngredientFromOrderHandler(
      _orderRepo,
      _menuItemRepo,
      _stockRepo,
      NullLogger<RemoveIngredientFromOrderHandler>.Instance
    );

    // Ketchup is not in Cheeseburger
    var removeCommand = new RemoveIngredientFromOrderCommand(orderId, burger.Id, Ingredient.Ketchup);

    // Act
    var removeResult = await removeHandler.HandleAsync(removeCommand);

    // Assert
    removeResult.IsFailure.Should().BeTrue();
    removeResult.Error!.Code.Should().Be("InvalidRemovedIngredient");
  }

  [Fact]
  public async Task Given_MenuItemWithMultipleSameIngredients_When_CheckingIngredientCounts_Then_CountsAreAccurate()
  {
    // Arrange
    var doubleBurger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(15.00m, Currency.USD),
      "Double Cheeseburger",
      "https://example.com/double.jpg",
      "Double burger",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.BeefPatty, Ingredient.Cheese, Ingredient.Cheese]
    ).Value;

    // Act & Assert
    doubleBurger.IngredientCounts[Ingredient.Bun].Should().Be(1);
    doubleBurger.IngredientCounts[Ingredient.BeefPatty].Should().Be(2);
    doubleBurger.IngredientCounts[Ingredient.Cheese].Should().Be(2);
  }

  [Fact]
  public async Task Given_MenuItemWithCounts_When_FilteringOnlyAvailable_Then_EvaluatesStockAgainstCountRequirement()
  {
    // Arrange
    var doubleBurger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(15.00m, Currency.USD),
      "Double Cheeseburger",
      "https://example.com/double.jpg",
      "Double burger",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.BeefPatty, Ingredient.Cheese]
    ).Value;
    await _menuItemRepo.AddAsync(doubleBurger);

    await _stockRepo.SetStockAsync(Ingredient.Bun, 5);
    await _stockRepo.SetStockAsync(Ingredient.Cheese, 5);
    await _stockRepo.SetStockAsync(Ingredient.BeefPatty, 1); // Only 1 BeefPatty available, but 2 are required!

    var handler = new GetMenuItemsHandler(_menuItemRepo, _stockRepo, NullLogger<GetMenuItemsHandler>.Instance);

    // Act
    var result = await handler.HandleAsync(new GetMenuItemsQuery(OnlyAvailable: true));

    // Assert
    result.IsSuccess.Should().BeTrue();
    result.Value.Should().NotContain(item => item.Id == doubleBurger.Id);

    // Now update stock to 2 BeefPatties
    await _stockRepo.SetStockAsync(Ingredient.BeefPatty, 2);
    var result2 = await handler.HandleAsync(new GetMenuItemsQuery(OnlyAvailable: true));
    result2.Value.Should().Contain(item => item.Id == doubleBurger.Id);
  }

  [Fact]
  public async Task Given_OrderWithMoreRemovedThanInItem_When_OrderPlaced_Then_FailsWithInvalidRemovedIngredient()
  {
    // Arrange
    var student = Student.Create(Guid.NewGuid(), "George", "Clark", "1234567896").Value;
    await _studentRepo.AddAsync(student);

    var burger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(10.00m, Currency.USD),
      "Cheeseburger",
      "https://example.com/burger.jpg",
      "Burger with cheese and patty",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese] // Only 1 Cheese!
    ).Value;
    await _menuItemRepo.AddAsync(burger);

    var handler = new CreateOrderHandler(
      _orderRepo,
      _studentRepo,
      _menuItemRepo,
      _stockRepo,
      _paymentRepo,
      _paymentProvider,
      NullLogger<CreateOrderHandler>.Instance,

      BeforeCutoff
    );

    var now = DateTime.UtcNow;
    // Trying to remove Cheese TWICE when there's only 1 Cheese
    var command = new CreateOrderCommand(
      student.Id,
      new CreateOrderPickupWindowRequest(now.AddHours(1), now.AddHours(1).AddMinutes(15)),
      null,
      null,
      [new CreateOrderLineRequest(burger.Id, 1, [Ingredient.Cheese, Ingredient.Cheese])]
    );

    // Act
    var result = await handler.HandleAsync(command);

    // Assert
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidRemovedIngredient");
  }

  [Fact]
  public async Task Given_CancelledOrder_When_StudentAttemptsToRemoveIngredient_Then_FailsWithInvalidOrderStatusTransition()
  {
    // Arrange
    var student = Student.Create(Guid.NewGuid(), "Hannah", "Abbott", "1234567897").Value;
    await _studentRepo.AddAsync(student);

    var burger = MenuItem.Create(
      Guid.NewGuid(),
      new Price(10.00m, Currency.USD),
      "Cheeseburger",
      "https://example.com/burger.jpg",
      "Burger with cheese and patty",
      [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]
    ).Value;
    await _menuItemRepo.AddAsync(burger);

    await _stockRepo.SetStockAsync(Ingredient.Bun, 10);
    await _stockRepo.SetStockAsync(Ingredient.BeefPatty, 10);
    await _stockRepo.SetStockAsync(Ingredient.Cheese, 10);

    var createHandler = new CreateOrderHandler(
      _orderRepo,
      _studentRepo,
      _menuItemRepo,
      _stockRepo,
      _paymentRepo,
      _paymentProvider,
      NullLogger<CreateOrderHandler>.Instance,

      BeforeCutoff
    );

    var now = DateTime.UtcNow;
    var createCommand = new CreateOrderCommand(
      student.Id,
      new CreateOrderPickupWindowRequest(now.AddHours(1), now.AddHours(1).AddMinutes(15)),
      null,
      null,
      [new CreateOrderLineRequest(burger.Id, 1)]
    );

    var createResult = await createHandler.HandleAsync(createCommand);
    var orderId = createResult.Value.Id;

    var order = await _orderRepo.GetByIdAsync(orderId);
    order!.Cancel();
    await _orderRepo.UpdateAsync(order);

    var removeHandler = new RemoveIngredientFromOrderHandler(
      _orderRepo,
      _menuItemRepo,
      _stockRepo,
      NullLogger<RemoveIngredientFromOrderHandler>.Instance
    );

    var removeCommand = new RemoveIngredientFromOrderCommand(orderId, burger.Id, Ingredient.Cheese);

    // Act
    var removeResult = await removeHandler.HandleAsync(removeCommand);

    // Assert
    removeResult.IsFailure.Should().BeTrue();
    removeResult.Error!.Code.Should().Be("InvalidOrderStatusTransition");
  }

  [Fact]
  public async Task Given_StocksQuery_When_GetStocks_Then_ReturnsAllConfiguredStockItems()
  {
    // Arrange
    var handler = new GetStocksHandler(_stockRepo, NullLogger<GetStocksHandler>.Instance);

    // Act
    var result = await handler.HandleAsync(new GetStocksQuery());

    // Assert
    result.IsSuccess.Should().BeTrue();
    result.Value.Should().NotBeEmpty();
    result.Value.Should().Contain(s => s.Ingredient == Ingredient.Potato);
  }
}
