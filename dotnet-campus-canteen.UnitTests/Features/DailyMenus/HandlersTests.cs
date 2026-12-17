using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.DeleteDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;
using dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public sealed class CreateDailyMenuHandlerTests
{
    [Fact]
    public async Task Given_FutureDate_When_Handling_Then_PersistsMenuAndReturnsId()
    {
        var repository = new FakeDailyMenuRepository();
        var handler = new CreateDailyMenuHandler(repository, NullLogger<CreateDailyMenuHandler>.Instance, new TestCanteenClock(DateOnly.FromDateTime(DateTime.Today)));
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

        var result = await handler.HandleAsync(new CreateDailyMenuCommand(date));

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBeEmpty();
        repository.Menus.Should().ContainSingle(menu => menu.MenuDate == date);
    }

    [Fact]
    public async Task Given_PastDate_When_Handling_Then_ReturnsValidationFailureWithoutPersistence()
    {
        var repository = new FakeDailyMenuRepository();
        var handler = new CreateDailyMenuHandler(repository, NullLogger<CreateDailyMenuHandler>.Instance, new TestCanteenClock(DateOnly.FromDateTime(DateTime.Today)));

        var result = await handler.HandleAsync(new CreateDailyMenuCommand(DateOnly.FromDateTime(DateTime.Today.AddDays(-1))));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidDailyMenuDate");
        repository.Menus.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RepositoryFailure_When_Handling_Then_ReturnsFailure()
    {
        var repository = new FakeDailyMenuRepository
        {
            AddResult = Result.Failure(new Error("Conflict", "Duplicate date"))
        };
        var handler = new CreateDailyMenuHandler(repository, NullLogger<CreateDailyMenuHandler>.Instance, new TestCanteenClock(DateOnly.FromDateTime(DateTime.Today)));

        var result = await handler.HandleAsync(new CreateDailyMenuCommand(DateOnly.FromDateTime(DateTime.Today)));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Conflict");
    }
}

public sealed class GetDailyMenuByIdHandlerTests
{
    [Fact]
    public async Task Given_ExistingMenu_When_QueryingById_Then_ReturnsMappedMenu()
    {
        var repository = new FakeDailyMenuRepository();
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today)).Value;
        repository.Menus.Add(menu);
        var handler = new GetDailyMenuByIdHandler(repository, NullLogger<GetDailyMenuByIdHandler>.Instance);

        var result = await handler.HandleAsync(new GetDailyMenuByIdQuery(menu.Id));

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(menu.Id);
        result.Value.MenuDate.Should().Be(menu.MenuDate);
    }

    [Fact]
    public async Task Given_MissingMenu_When_QueryingById_Then_ReturnsNotFound()
    {
        var handler = new GetDailyMenuByIdHandler(new FakeDailyMenuRepository(), NullLogger<GetDailyMenuByIdHandler>.Instance);

        var result = await handler.HandleAsync(new GetDailyMenuByIdQuery(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("DailyMenuNotFound");
    }
}

public sealed class GetDailyMenusHandlerTests
{
    [Fact]
    public async Task Given_Menus_When_QueryingAll_Then_ReturnsMappedCollection()
    {
        var repository = new FakeDailyMenuRepository();
        repository.Menus.Add(DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today)).Value);
        var handler = new GetDailyMenusHandler(repository, NullLogger<GetDailyMenusHandler>.Instance);

        var result = await handler.HandleAsync(new GetDailyMenusQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_NoMenus_When_QueryingAll_Then_ReturnsEmptyCollection()
    {
        var handler = new GetDailyMenusHandler(new FakeDailyMenuRepository(), NullLogger<GetDailyMenusHandler>.Instance);

        var result = await handler.HandleAsync(new GetDailyMenusQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }
}

public sealed class UpdateDailyMenuHandlerTests
{
    [Fact]
    public async Task Given_ExistingMenuAndValidDate_When_Handling_Then_UpdatesDate()
    {
        var repository = new FakeDailyMenuRepository();
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today)).Value;
        repository.Menus.Add(menu);
        var handler = new UpdateDailyMenuHandler(repository, NullLogger<UpdateDailyMenuHandler>.Instance, new TestCanteenClock(DateOnly.FromDateTime(DateTime.Today)));
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(2));

        var result = await handler.HandleAsync(new UpdateDailyMenuCommand(menu.Id, date, default));

        result.IsSuccess.Should().BeTrue();
        result.Value.MenuDate.Should().Be(date);
    }

    [Fact]
    public async Task Given_MissingMenu_When_Updating_Then_ReturnsNotFound()
    {
        var handler = new UpdateDailyMenuHandler(new FakeDailyMenuRepository(), NullLogger<UpdateDailyMenuHandler>.Instance, new TestCanteenClock(DateOnly.FromDateTime(DateTime.Today)));

        var result = await handler.HandleAsync(new UpdateDailyMenuCommand(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), default));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("DailyMenuNotFound");
    }

    [Fact]
    public async Task Given_PastDate_When_Updating_Then_ReturnsValidationFailureAndPreservesDate()
    {
        var repository = new FakeDailyMenuRepository();
        var originalDate = DateOnly.FromDateTime(DateTime.Today);
        var menu = DailyMenu.Create(Guid.NewGuid(), originalDate, originalDate).Value;
        repository.Menus.Add(menu);
        var handler = new UpdateDailyMenuHandler(repository, NullLogger<UpdateDailyMenuHandler>.Instance, new TestCanteenClock(DateOnly.FromDateTime(DateTime.Today)));

        var result = await handler.HandleAsync(new UpdateDailyMenuCommand(menu.Id, DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), default));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidDailyMenuDate");
        menu.MenuDate.Should().Be(originalDate);
    }

    [Fact]
    public async Task Given_RepositoryFailure_When_Updating_Then_ReturnsFailure()
    {
        var repository = new FakeDailyMenuRepository
        {
            UpdateResult = Result.Failure(new Error("Conflict", "Update rejected"))
        };
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today)).Value;
        repository.Menus.Add(menu);
        var handler = new UpdateDailyMenuHandler(repository, NullLogger<UpdateDailyMenuHandler>.Instance, new TestCanteenClock(DateOnly.FromDateTime(DateTime.Today)));

        var result = await handler.HandleAsync(new UpdateDailyMenuCommand(menu.Id, DateOnly.FromDateTime(DateTime.Today.AddDays(1)), default));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Conflict");
    }
}

public sealed class DeleteDailyMenuHandlerTests
{
    [Fact]
    public async Task Given_ExistingMenu_When_Deleting_Then_RemovesMenu()
    {
        var repository = new FakeDailyMenuRepository();
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today)).Value;
        repository.Menus.Add(menu);
        var handler = new DeleteDailyMenuHandler(repository, NullLogger<DeleteDailyMenuHandler>.Instance);

        var result = await handler.HandleAsync(new DeleteDailyMenuCommand(menu.Id));

        result.IsSuccess.Should().BeTrue();
        repository.Menus.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DeleteFailure_When_Deleting_Then_ReturnsRepositoryFailure()
    {
        var repository = new FakeDailyMenuRepository
        {
            DeleteResult = Result.Failure(new Error("DailyMenuNotFound", "Missing"))
        };
        var handler = new DeleteDailyMenuHandler(repository, NullLogger<DeleteDailyMenuHandler>.Instance);

        var result = await handler.HandleAsync(new DeleteDailyMenuCommand(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("DailyMenuNotFound");
    }
}
