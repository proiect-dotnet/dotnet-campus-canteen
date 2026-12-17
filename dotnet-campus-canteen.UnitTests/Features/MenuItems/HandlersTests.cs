using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.DeleteMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public sealed class CreateMenuItemHandlerTests
{
    [Fact]
    public async Task Given_ValidCommand_When_Handling_Then_PersistsItemAndReturnsId()
    {
        var repository = new FakeMenuItemRepository();
        var handler = new CreateMenuItemHandler(repository, NullLogger<CreateMenuItemHandler>.Instance);
        var command = new CreateMenuItemCommand(4.5m, Currency.EUR, "Pasta", "", null, null);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBeEmpty();
        repository.Items.Should().ContainSingle(item => item.Name == "Pasta" && item.Price.Value == 4.5m);
    }

    [Fact]
    public async Task Given_CommandWithoutCurrency_When_Handling_Then_DefaultsToRon()
    {
        var repository = new FakeMenuItemRepository();
        var handler = new CreateMenuItemHandler(repository, NullLogger<CreateMenuItemHandler>.Instance);
        var command = new CreateMenuItemCommand(4.5m, null, "Ciorbă", "", null, null);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeTrue();
        repository.Items.Should().ContainSingle()
            .Which.Price.Currency.Should().Be(Currency.RON);
    }

    [Fact]
    public async Task Given_CommandWithExplicitCurrency_When_Handling_Then_KeepsThatCurrency()
    {
        var repository = new FakeMenuItemRepository();
        var handler = new CreateMenuItemHandler(repository, NullLogger<CreateMenuItemHandler>.Instance);
        var command = new CreateMenuItemCommand(4.5m, Currency.EUR, "Pasta", "", null, null);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeTrue();
        repository.Items.Should().ContainSingle()
            .Which.Price.Currency.Should().Be(Currency.EUR);
    }

    [Fact]
    public async Task Given_InvalidCommand_When_Handling_Then_ReturnsValidationFailureWithoutPersistence()
    {
        var repository = new FakeMenuItemRepository();
        var handler = new CreateMenuItemHandler(repository, NullLogger<CreateMenuItemHandler>.Instance);
        var command = new CreateMenuItemCommand(-1m, Currency.EUR, "Pasta", "", null, null);

        var result = await handler.HandleAsync(command);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidMenuItemPrice");
        repository.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RepositoryFailure_When_Handling_Then_ReturnsFailureWithoutSuccessResponse()
    {
        var repository = new FakeMenuItemRepository
        {
            AddResult = Result.Failure(new Error("Conflict", "The item already exists."))
        };
        var handler = new CreateMenuItemHandler(repository, NullLogger<CreateMenuItemHandler>.Instance);
        var command = new CreateMenuItemCommand(4.5m, Currency.EUR, "Pasta", "", null, null);

        var result = await handler.HandleAsync(command);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Conflict");
        repository.Items.Should().BeEmpty();
    }
}

public sealed class GetMenuItemByIdHandlerTests
{
    [Fact]
    public async Task Given_ExistingItem_When_QueryingById_Then_ReturnsMappedResponse()
    {
        var repository = new FakeMenuItemRepository();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value;
        repository.Items.Add(item);
        var handler = new GetMenuItemByIdHandler(repository, NullLogger<GetMenuItemByIdHandler>.Instance);

        var result = await handler.HandleAsync(new GetMenuItemByIdQuery(item.Id));

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(item.Id);
        result.Value.Name.Should().Be("Soup");
        result.Value.Price.Should().Be(4m);
    }

    [Fact]
    public async Task Given_MissingItem_When_QueryingById_Then_ReturnsNotFound()
    {
        var handler = new GetMenuItemByIdHandler(new FakeMenuItemRepository(), NullLogger<GetMenuItemByIdHandler>.Instance);

        var result = await handler.HandleAsync(new GetMenuItemByIdQuery(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("MenuItemNotFound");
    }
}

public sealed class GetMenuItemsHandlerTests
{
    [Fact]
    public async Task Given_Items_When_QueryingAll_Then_ReturnsMappedItems()
    {
        var repository = new FakeMenuItemRepository();
        repository.Items.Add(MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value);
        var handler = new GetMenuItemsHandler(repository, new FakeStockRepository(), NullLogger<GetMenuItemsHandler>.Instance);

        var result = await handler.HandleAsync(new GetMenuItemsQuery(null));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle(item => item.Name == "Soup" && item.Currency == Currency.EUR);
    }

    [Fact]
    public async Task Given_AvailabilityFilter_When_IngredientsAreOutOfStock_Then_ExcludesItem()
    {
        var repository = new FakeMenuItemRepository();
        var stock = new FakeStockRepository();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup", ingredients: [Ingredient.Tomato]).Value;
        repository.Items.Add(item);
        stock.SetStock(Ingredient.Tomato, 0);
        var handler = new GetMenuItemsHandler(repository, stock, NullLogger<GetMenuItemsHandler>.Instance);

        var result = await handler.HandleAsync(new GetMenuItemsQuery(true));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }
}

public sealed class UpdateMenuItemHandlerTests
{
    [Fact]
    public async Task Given_ExistingItemAndValidCommand_When_Handling_Then_UpdatesAndReturnsItem()
    {
        var repository = new FakeMenuItemRepository();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value;
        repository.Items.Add(item);
        var handler = new UpdateMenuItemHandler(repository, NullLogger<UpdateMenuItemHandler>.Instance);

        var result = await handler.HandleAsync(new UpdateMenuItemCommand(item.Id, "Salad", "Fresh", 5m, Currency.USD, null, null));

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Salad");
        result.Value.Currency.Should().Be(Currency.USD);
        item.Description.Should().Be("Fresh");
    }

    [Fact]
    public async Task Given_MissingItem_When_Updating_Then_ReturnsNotFound()
    {
        var handler = new UpdateMenuItemHandler(new FakeMenuItemRepository(), NullLogger<UpdateMenuItemHandler>.Instance);

        var result = await handler.HandleAsync(new UpdateMenuItemCommand(Guid.NewGuid(), "Salad", null, 5m, null, null, null));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("MenuItemNotFound");
    }

    [Fact]
    public async Task Given_InvalidCurrency_When_Updating_Then_ReturnsCurrencyFailure()
    {
        var repository = new FakeMenuItemRepository();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value;
        repository.Items.Add(item);
        var handler = new UpdateMenuItemHandler(repository, NullLogger<UpdateMenuItemHandler>.Instance);

        var result = await handler.HandleAsync(new UpdateMenuItemCommand(item.Id, "Salad", null, 5m, (Currency)99, null, null));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidCurrency");
        item.Name.Should().Be("Soup");
    }

    [Fact]
    public async Task Given_RepositoryFailure_When_Updating_Then_ReturnsFailure()
    {
        var repository = new FakeMenuItemRepository
        {
            UpdateResult = Result.Failure(new Error("Conflict", "Update rejected"))
        };
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value;
        repository.Items.Add(item);
        var handler = new UpdateMenuItemHandler(repository, NullLogger<UpdateMenuItemHandler>.Instance);

        var result = await handler.HandleAsync(new UpdateMenuItemCommand(item.Id, "Salad", null, 5m, null, null, null));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Conflict");
    }
}

public sealed class UpdateMenuItemPriceHandlerTests
{
    [Fact]
    public async Task Given_ExistingItemAndValidPrice_When_Handling_Then_UpdatesPrice()
    {
        var repository = new FakeMenuItemRepository();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value;
        repository.Items.Add(item);
        var handler = new UpdateMenuItemPriceHandler(repository, NullLogger<UpdateMenuItemPriceHandler>.Instance);

        var result = await handler.HandleAsync(new UpdateMenuItemPriceCommand(item.Id, 6m, Currency.RON));

        result.IsSuccess.Should().BeTrue();
        result.Value.Price.Should().Be(6m);
        item.Price.Should().Be(new Price(6m, Currency.RON));
    }

    [Fact]
    public async Task Given_NegativePrice_When_Handling_Then_ReturnsFailureAndPreservesPrice()
    {
        var repository = new FakeMenuItemRepository();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value;
        repository.Items.Add(item);
        var handler = new UpdateMenuItemPriceHandler(repository, NullLogger<UpdateMenuItemPriceHandler>.Instance);

        var result = await handler.HandleAsync(new UpdateMenuItemPriceCommand(item.Id, -1m, Currency.EUR));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidMenuItemPrice");
        item.Price.Should().Be(new Price(4m, Currency.EUR));
    }

    [Fact]
    public async Task Given_RepositoryFailure_When_UpdatingPrice_Then_ReturnsFailure()
    {
        var repository = new FakeMenuItemRepository
        {
            UpdateResult = Result.Failure(new Error("Conflict", "Update rejected"))
        };
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value;
        repository.Items.Add(item);
        var handler = new UpdateMenuItemPriceHandler(repository, NullLogger<UpdateMenuItemPriceHandler>.Instance);

        var result = await handler.HandleAsync(new UpdateMenuItemPriceCommand(item.Id, 6m, Currency.EUR));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Conflict");
    }
}

public sealed class DeleteMenuItemHandlerTests
{
    [Fact]
    public async Task Given_ExistingItemReferencedByMenu_When_Deleting_Then_DeletesAndCascadesReference()
    {
        var items = new FakeMenuItemRepository();
        var menus = new FakeDailyMenuRepository();
        var item = MenuItem.Create(Guid.NewGuid(), new Price(4m, Currency.EUR), "Soup").Value;
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today)).Value;
        menu.AddMenuItem(item.Id);
        items.Items.Add(item);
        menus.Menus.Add(menu);
        var handler = new DeleteMenuItemHandler(items, menus, NullLogger<DeleteMenuItemHandler>.Instance);

        var result = await handler.HandleAsync(new DeleteMenuItemCommand(item.Id));

        result.IsSuccess.Should().BeTrue();
        items.Items.Should().BeEmpty();
        menu.MenuItemIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DeleteFailure_When_Deleting_Then_ReturnsRepositoryFailure()
    {
        var items = new FakeMenuItemRepository
        {
            DeleteResult = Result.Failure(new Error("MenuItemNotFound", "Missing"))
        };
        var handler = new DeleteMenuItemHandler(items, new FakeDailyMenuRepository(), NullLogger<DeleteMenuItemHandler>.Instance);

        var result = await handler.HandleAsync(new DeleteMenuItemCommand(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("MenuItemNotFound");
    }
}
