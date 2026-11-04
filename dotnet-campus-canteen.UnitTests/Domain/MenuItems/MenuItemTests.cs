using FluentAssertions;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Tests.Domain.MenuItems;

public sealed class MenuItemTests
{
    [Fact]
    public void Given_ValidValues_When_CreatingMenuItem_Then_ReturnsItemWithValues()
    {
        var id = Guid.NewGuid();

        var result = MenuItem.Create(id, new Price(4.50m, Currency.EUR), "Pasta", "https://example.com/pasta");

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(id);
        result.Value.Name.Should().Be("Pasta");
        result.Value.Price.Should().Be(new Price(4.50m, Currency.EUR));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-0.01)]
    public void Given_NegativePrice_When_CreatingMenuItem_Then_ReturnsPriceFailure(decimal price)
    {
        var result = MenuItem.Create(Guid.NewGuid(), new Price(price, Currency.EUR), "Pasta");

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidMenuItemPrice");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Given_BlankName_When_CreatingMenuItem_Then_ReturnsNameFailure(string? name)
    {
        var result = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), name!);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidMenuItemName");
    }

    [Fact]
    public void Given_InvalidImageUrl_When_CreatingMenuItem_Then_ReturnsUrlFailure()
    {
        var result = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), "Pasta", "not-a-url");

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidMenuItemImgUrl");
    }

    [Fact]
    public void Given_ExistingMenuItem_When_SettingValidValues_Then_UpdatesState()
    {
        var item = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), "Pasta").Value;

        var nameResult = item.SetName("Soup");
        var priceResult = item.SetPrice(new Price(2m, Currency.RON));
        var urlResult = item.SetImgUrl("https://example.com/soup");

        nameResult.IsSuccess.Should().BeTrue();
        priceResult.IsSuccess.Should().BeTrue();
        urlResult.IsSuccess.Should().BeTrue();
        item.Name.Should().Be("Soup");
        item.Price.Should().Be(new Price(2m, Currency.RON));
        item.ImgUrl.Should().Be("https://example.com/soup");
    }

    [Fact]
    public void Given_ExistingMenuItem_When_UpdateHasInvalidName_Then_PreservesState()
    {
        var item = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), "Pasta").Value;

        var result = item.Update(" ", new Price(2m, Currency.EUR));

        result.IsFailure.Should().BeTrue();
        item.Name.Should().Be("Pasta");
        item.Price.Should().Be(new Price(1m, Currency.EUR));
    }

    [Fact]
    public void Given_InvalidName_When_SettingName_Then_PreservesName()
    {
        var item = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), "Pasta").Value;

        var result = item.SetName("");

        result.Error!.Code.Should().Be("InvalidMenuItemName");
        item.Name.Should().Be("Pasta");
    }

    [Fact]
    public void Given_InvalidPrice_When_SettingPrice_Then_PreservesPrice()
    {
        var item = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), "Pasta").Value;

        var result = item.SetPrice(new Price(-1m, Currency.EUR));

        result.Error!.Code.Should().Be("InvalidMenuItemPrice");
        item.Price.Should().Be(new Price(1m, Currency.EUR));
    }

    [Fact]
    public void Given_InvalidImageUrl_When_SettingImageUrl_Then_PreservesImageUrl()
    {
        var item = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), "Pasta", "https://example.com/pasta").Value;

        var result = item.SetImgUrl("invalid");

        result.Error!.Code.Should().Be("InvalidMenuItemImgUrl");
        item.ImgUrl.Should().Be("https://example.com/pasta");
    }

    [Fact]
    public void Given_ValidUpdateDetails_When_Updating_Then_ChangesOptionalValues()
    {
        var item = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), "Pasta").Value;

        var result = item.UpdateDetails("Soup", new Price(2m, Currency.RON), "Hot", "https://example.com/soup", [Ingredient.Tomato]);

        result.IsSuccess.Should().BeTrue();
        item.Description.Should().Be("Hot");
        item.ImgUrl.Should().Be("https://example.com/soup");
        item.Ingredients.Should().ContainSingle().Which.Should().Be(Ingredient.Tomato);
    }

    [Fact]
    public void Given_InvalidImageUrl_When_Updating_Then_PreservesAllState()
    {
        var item = MenuItem.Create(Guid.NewGuid(), new Price(1m, Currency.EUR), "Pasta").Value;

        var result = item.Update("Soup", new Price(2m, Currency.EUR), imgUrl: "invalid");

        result.Error!.Code.Should().Be("InvalidMenuItemImgUrl");
        item.Name.Should().Be("Pasta");
        item.Price.Should().Be(new Price(1m, Currency.EUR));
    }
}
