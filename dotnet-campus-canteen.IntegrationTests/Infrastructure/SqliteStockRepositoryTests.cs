using dotnet_campus_canteen.Infrastructure;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Infrastructure;

public class SqliteStockRepositoryTests : IDisposable
{
  private readonly SqliteConnection _connection;
  private readonly CampusCanteenDbContext _context;
  private readonly SqliteStockRepository _repository;

  public SqliteStockRepositoryTests()
  {
    _connection = new SqliteConnection("Data Source=:memory:");
    _connection.Open();

    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(_connection)
      .Options;

    _context = new CampusCanteenDbContext(options);
    _context.Database.EnsureCreated();

    _repository = new SqliteStockRepository(_context);
  }

  public void Dispose()
  {
    _context.Dispose();
    _connection.Dispose();
  }

  [Fact]
  public async Task Given_SeededDatabase_When_GetStock_Then_ReturnsInitialQuantity()
  {
    // Arrange
    var ingredient = Ingredient.Potato;

    // Act
    var stock = await _repository.GetStockAsync(ingredient);

    // Assert
    stock.Should().Be(100);
  }

  [Fact]
  public async Task Given_UnknownIngredient_When_GetStock_Then_ReturnsZero()
  {
    // Arrange
    var unknownIngredient = (Ingredient)999;

    // Act
    var stock = await _repository.GetStockAsync(unknownIngredient);

    // Assert
    stock.Should().Be(0);
  }

  [Fact]
  public async Task Given_SeededDatabase_When_GetAllStocks_Then_ReturnsAllConfiguredIngredients()
  {
    // Arrange
    var expectedCount = 12;

    // Act
    var allStocks = await _repository.GetAllStocksAsync();

    // Assert
    allStocks.Should().HaveCount(expectedCount);
    allStocks[Ingredient.Potato].Should().Be(100);
    allStocks[Ingredient.Bread].Should().Be(50);
    allStocks[Ingredient.Rice].Should().Be(90);
  }

  [Fact]
  public async Task Given_ExistingIngredient_When_SetStock_Then_UpdatesQuantityInDatabase()
  {
    // Arrange
    var ingredient = Ingredient.Potato;
    var newQuantity = 42;

    // Act
    await _repository.SetStockAsync(ingredient, newQuantity);

    // Assert
    (await _repository.GetStockAsync(ingredient)).Should().Be(newQuantity);
  }

  [Fact]
  public async Task Given_NegativeQuantity_When_SetStock_Then_ThrowsArgumentOutOfRangeException()
  {
    // Arrange
    var ingredient = Ingredient.Potato;
    var negativeQuantity = -5;

    // Act
    var act = () => _repository.SetStockAsync(ingredient, negativeQuantity);

    // Assert
    await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
      .WithParameterName("quantity");
  }

  [Fact]
  public async Task Given_ExistingIngredient_When_AddStock_Then_IncrementsQuantity()
  {
    // Arrange
    var ingredient = Ingredient.Potato;
    var initialStock = await _repository.GetStockAsync(ingredient);
    var addedQuantity = 25;

    // Act
    await _repository.AddStockAsync(ingredient, addedQuantity);

    // Assert
    (await _repository.GetStockAsync(ingredient)).Should().Be(initialStock + addedQuantity);
  }

  [Fact]
  public async Task Given_NegativeQuantity_When_AddStock_Then_ThrowsArgumentOutOfRangeException()
  {
    // Arrange
    var ingredient = Ingredient.Potato;
    var negativeQuantity = -10;

    // Act
    var act = () => _repository.AddStockAsync(ingredient, negativeQuantity);

    // Assert
    await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
      .WithParameterName("quantity");
  }

  [Fact]
  public async Task Given_SufficientStock_When_DeductStocks_Then_SucceedsAndDecrementsQuantity()
  {
    // Arrange
    var ingredient = Ingredient.Cheese;
    var initialStock = await _repository.GetStockAsync(ingredient);
    var quantityToDeduct = 15;

    // Act
    var result = await _repository.DeductStocksAsync(new Dictionary<Ingredient, int> { [ingredient] = quantityToDeduct });

    // Assert
    result.IsSuccess.Should().BeTrue();
    (await _repository.GetStockAsync(ingredient)).Should().Be(initialStock - quantityToDeduct);
  }

  [Fact]
  public async Task Given_InsufficientStock_When_DeductStocks_Then_FailsWithInsufficientStockAndKeepsQuantityUnchanged()
  {
    // Arrange
    var ingredient = Ingredient.Cheese;
    var initialStock = await _repository.GetStockAsync(ingredient);
    var excessQuantity = initialStock + 100;

    // Act
    var result = await _repository.DeductStocksAsync(new Dictionary<Ingredient, int> { [ingredient] = excessQuantity });

    // Assert
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InsufficientStock");
    result.Error.Message.Should().Be($"Not enough stock for ingredient 'Cheese'. Required: {excessQuantity}, Available: {initialStock}");
    (await _repository.GetStockAsync(ingredient)).Should().Be(initialStock);
  }

  [Fact]
  public async Task Given_OneIngredientMissing_When_DeductStocks_Then_NoIngredientIsDeducted()
  {
    // Arrange
    var initialCheese = await _repository.GetStockAsync(Ingredient.Cheese);
    var initialPotato = await _repository.GetStockAsync(Ingredient.Potato);
    var required = new Dictionary<Ingredient, int>
    {
      [Ingredient.Cheese] = 1,
      [Ingredient.Potato] = initialPotato + 1
    };

    // Act
    var result = await _repository.DeductStocksAsync(required);

    // Assert
    result.IsFailure.Should().BeTrue();
    (await _repository.GetStockAsync(Ingredient.Cheese)).Should().Be(initialCheese);
    (await _repository.GetStockAsync(Ingredient.Potato)).Should().Be(initialPotato);
  }

  [Fact]
  public async Task Given_EmptyRequirements_When_DeductStocks_Then_SucceedsWithoutModifyingStock()
  {
    // Arrange
    var initialStocks = await _repository.GetAllStocksAsync();

    // Act
    var result = await _repository.DeductStocksAsync(new Dictionary<Ingredient, int>());

    // Assert
    result.IsSuccess.Should().BeTrue();
    (await _repository.GetAllStocksAsync()).Should().Equal(initialStocks);
  }

  [Fact]
  public async Task Given_SeededDatabase_When_GetAllPrices_Then_ReturnsAllConfiguredPrices()
  {
    // Arrange
    var expectedCount = 12;

    // Act
    var allPrices = await _repository.GetAllPricesAsync();

    // Assert
    allPrices.Should().HaveCount(expectedCount);
    allPrices[Ingredient.Chicken].Should().Be(12.00m);
    allPrices[Ingredient.Potato].Should().Be(2.50m);
    allPrices[Ingredient.BeefPatty].Should().Be(10.00m);
  }
}
