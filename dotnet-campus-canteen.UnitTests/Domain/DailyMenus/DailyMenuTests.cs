using FluentAssertions;
using dotnet_campus_canteen.Domain.DailyMenus;

namespace dotnet_campus_canteen.Tests.Domain.DailyMenus;

public sealed class DailyMenuTests
{
    [Fact]
    public void Given_TodayDate_When_CreatingDailyMenu_Then_ReturnsMenu()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        var result = DailyMenu.Create(Guid.NewGuid(), today);

        result.IsSuccess.Should().BeTrue();
        result.Value.MenuDate.Should().Be(today);
    }

    [Fact]
    public void Given_PastDate_When_CreatingDailyMenu_Then_ReturnsDateFailure()
    {
        var result = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today.AddDays(-1)));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidDailyMenuDate");
    }

    [Fact]
    public void Given_NewMenuItem_When_AddingToDailyMenu_Then_ContainsItem()
    {
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today)).Value;
        var itemId = Guid.NewGuid();

        var result = menu.AddMenuItem(itemId);

        result.IsSuccess.Should().BeTrue();
        menu.MenuItemIds.Should().ContainSingle().Which.Should().Be(itemId);
    }

    [Fact]
    public void Given_ExistingMenuItem_When_AddingAgain_Then_ReturnsDuplicateFailure()
    {
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today)).Value;
        var itemId = Guid.NewGuid();
        menu.AddMenuItem(itemId);

        var result = menu.AddMenuItem(itemId);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("DuplicateMenuItem");
    }

    [Fact]
    public void Given_MissingMenuItem_When_Removing_Then_ReturnsNotFoundFailure()
    {
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today)).Value;

        var result = menu.RemoveMenuItem(Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("MenuItemNotFound");
    }

    [Fact]
    public void Given_ValidFutureDate_When_SettingDate_Then_ChangesDate()
    {
        var menu = DailyMenu.Create(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today)).Value;
        var futureDate = DateOnly.FromDateTime(DateTime.Today.AddDays(2));

        var result = menu.SetMenuDate(futureDate);

        result.IsSuccess.Should().BeTrue();
        menu.MenuDate.Should().Be(futureDate);
    }
}
