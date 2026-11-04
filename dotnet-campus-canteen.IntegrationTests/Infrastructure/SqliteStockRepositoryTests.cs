using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Infrastructure;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace dotnet_campus_canteen.Tests.Infrastructure;

public class SqliteStockRepositoryTests : IDisposable
{
  private readonly SqliteConnection _connection;
  private readonly AppDbContext _context;
  private readonly SqliteStockRepository _repository;

  public SqliteStockRepositoryTests()
  {
    _connection = new SqliteConnection("Data Source=:memory:");
    _connection.Open();

    var options = new DbContextOptionsBuilder<AppDbContext>()
      .UseSqlite(_connection)
      .Options;

    _context = new AppDbContext(options);
    _context.Database.EnsureCreated();

    _repository = new SqliteStockRepository(_context);
  }

  public void Dispose()
  {
    _context.Dispose();
    _connection.Dispose();
  }

  [Fact]
  public void Given_SeededDatabase_When_GetStock_Then_ReturnsInitialQuantity()
  {
    // Arrange
    var ingredient = Ingredient.Potato;

    // Act
    var stock = _repository.GetStock(ingredient);

    // Assert
    stock.Should().Be(100);
  }

  [Fact]
  public void Given_UnknownIngredient_When_GetStock_Then_ReturnsZero()
  {
    // Arrange
    var unknownIngredient = (Ingredient)999;

    // Act
    var stock = _repository.GetStock(unknownIngredient);

    // Assert
    stock.Should().Be(0);
  }

  [Fact]
  public void Given_SeededDatabase_When_GetAllStocks_Then_ReturnsAllConfiguredIngredients()
  {
    // Arrange
    var expectedCount = 12;

    // Act
    var allStocks = _repository.GetAllStocks();

    // Assert
    allStocks.Should().HaveCount(expectedCount);
    allStocks[Ingredient.Potato].Should().Be(100);
    allStocks[Ingredient.Bread].Should().Be(50);
    allStocks[Ingredient.Rice].Should().Be(90);
  }

  [Fact]
  public void Given_ExistingIngredient_When_SetStock_Then_UpdatesQuantityInDatabase()
  {
    // Arrange
    var ingredient = Ingredient.Potato;
    var newQuantity = 42;

    // Act
    _repository.SetStock(ingredient, newQuantity);

    // Assert
    _repository.GetStock(ingredient).Should().Be(newQuantity);
  }

  [Fact]
  public void Given_NegativeQuantity_When_SetStock_Then_ThrowsArgumentOutOfRangeException()
  {
    // Arrange
    var ingredient = Ingredient.Potato;
    var negativeQuantity = -5;

    // Act
    var act = () => _repository.SetStock(ingredient, negativeQuantity);

    // Assert
    act.Should().Throw<ArgumentOutOfRangeException>()
      .WithParameterName("quantity");
  }

  [Fact]
  public void Given_ExistingIngredient_When_AddStock_Then_IncrementsQuantity()
  {
    // Arrange
    var ingredient = Ingredient.Potato;
    var initialStock = _repository.GetStock(ingredient);
    var addedQuantity = 25;

    // Act
    _repository.AddStock(ingredient, addedQuantity);

    // Assert
    _repository.GetStock(ingredient).Should().Be(initialStock + addedQuantity);
  }

  [Fact]
  public void Given_NegativeQuantity_When_AddStock_Then_ThrowsArgumentOutOfRangeException()
  {
    // Arrange
    var ingredient = Ingredient.Potato;
    var negativeQuantity = -10;

    // Act
    var act = () => _repository.AddStock(ingredient, negativeQuantity);

    // Assert
    act.Should().Throw<ArgumentOutOfRangeException>()
      .WithParameterName("quantity");
  }

  [Fact]
  public void Given_SufficientStock_When_TryDeductStock_Then_ReturnsTrueAndDecrementsQuantity()
  {
    // Arrange
    var ingredient = Ingredient.Cheese;
    var initialStock = _repository.GetStock(ingredient);
    var quantityToDeduct = 15;

    // Act
    var result = _repository.TryDeductStock(ingredient, quantityToDeduct);

    // Assert
    result.Should().BeTrue();
    _repository.GetStock(ingredient).Should().Be(initialStock - quantityToDeduct);
  }

  [Fact]
  public void Given_InsufficientStock_When_TryDeductStock_Then_ReturnsFalseAndKeepsQuantityUnchanged()
  {
    // Arrange
    var ingredient = Ingredient.Cheese;
    var initialStock = _repository.GetStock(ingredient);
    var excessQuantity = initialStock + 100;

    // Act
    var result = _repository.TryDeductStock(ingredient, excessQuantity);

    // Assert
    result.Should().BeFalse();
    _repository.GetStock(ingredient).Should().Be(initialStock);
  }

  [Fact]
  public void Given_ZeroQuantity_When_TryDeductStock_Then_ReturnsTrueWithoutModifyingStock()
  {
    // Arrange
    var ingredient = Ingredient.Cheese;
    var initialStock = _repository.GetStock(ingredient);

    // Act
    var result = _repository.TryDeductStock(ingredient, 0);

    // Assert
    result.Should().BeTrue();
    _repository.GetStock(ingredient).Should().Be(initialStock);
  }

  [Fact]
  public void Given_NegativeQuantity_When_TryDeductStock_Then_AddsStockAndReturnsTrue()
  {
    // Arrange
    var ingredient = Ingredient.Cheese;
    var initialStock = _repository.GetStock(ingredient);
    var negativeQuantity = -20;

    // Act
    var result = _repository.TryDeductStock(ingredient, negativeQuantity);

    // Assert
    result.Should().BeTrue();
    _repository.GetStock(ingredient).Should().Be(initialStock + 20);
  }

  [Fact]
  public void Given_SeededDatabase_When_GetPrice_Then_ReturnsInitialPrice()
  {
    // Arrange
    var ingredient = Ingredient.Chicken;

    // Act
    var price = _repository.GetPrice(ingredient);

    // Assert
    price.Should().Be(12.00m);
  }

  [Fact]
  public void Given_ExistingIngredient_When_SetPrice_Then_UpdatesPriceInDatabase()
  {
    // Arrange
    var ingredient = Ingredient.Chicken;
    var newPrice = 14.75m;

    // Act
    _repository.SetPrice(ingredient, newPrice);

    // Assert
    _repository.GetPrice(ingredient).Should().Be(newPrice);
  }

  [Fact]
  public void Given_NegativePrice_When_SetPrice_Then_ThrowsArgumentOutOfRangeException()
  {
    // Arrange
    var ingredient = Ingredient.Chicken;
    var negativePrice = -1.00m;

    // Act
    var act = () => _repository.SetPrice(ingredient, negativePrice);

    // Assert
    act.Should().Throw<ArgumentOutOfRangeException>()
      .WithParameterName("price");
  }

  [Fact]
  public void Given_SeededDatabase_When_GetAllPrices_Then_ReturnsAllConfiguredPrices()
  {
    // Arrange
    var expectedCount = 12;

    // Act
    var allPrices = _repository.GetAllPrices();

    // Assert
    allPrices.Should().HaveCount(expectedCount);
    allPrices[Ingredient.Chicken].Should().Be(12.00m);
    allPrices[Ingredient.Potato].Should().Be(2.50m);
    allPrices[Ingredient.BeefPatty].Should().Be(10.00m);
  }
}
