using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Kitchen.GetKitchenFeedback;
using dotnet_campus_canteen.Features.Me.GetMyOrders;
using dotnet_campus_canteen.Features.Me.SubmitOrderFeedback;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Feedback;

public sealed class FeedbackHandlersTests
{
    private readonly FakeStudentAccountRepository _accountRepo = new();
    private readonly FakeStudentRepository _studentRepo = new();
    private readonly FakeOrderRepository _orderRepo = new();
    private readonly FakeOrderFeedbackRepository _feedbackRepo = new();
    private readonly FakeMenuItemRepository _menuItemRepo = new();
    private readonly FakeStockRepository _stockRepo = new();

    private (Student student, MenuItem item, Order pickedUpOrder) SeedPickedUpOrder(string userId = "user-1")
    {
        var student = Student.Create(Guid.NewGuid(), "Maria", "Ionescu", "0722112233").Value;
        _studentRepo.Students.Add(student);
        _accountRepo.Accounts.Add(StudentAccount.Create(userId, student.Id).Value);

        var item = MenuItem.Create(
            Guid.NewGuid(),
            new Price(18m, Currency.RON),
            "Tocăniță de legume",
            ingredients: [Ingredient.Potato],
            dietaryTags: [DietaryTags.Post, DietaryTags.Vegan]).Value;
        _menuItemRepo.Items.Add(item);

        var start = DateTime.UtcNow.AddDays(1);
        var window = PickupWindow.Create(start, start.AddMinutes(15)).Value;
        var line = OrderLine.Create(Guid.NewGuid(), item.Id, 1, item.Price).Value;
        var order = Order.Create(Guid.NewGuid(), student.Id, window, [line]).Value;
        order.Confirm(DateTimeOffset.UtcNow, new ReadyTimeEstimate(10, 14));
        order.MarkReady();
        order.MarkPickedUp();
        _orderRepo.Orders.Add(order);

        return (student, item, order);
    }

    [Fact]
    public async Task Given_PickedUpOrder_When_SubmitAndQueryFeedback_Then_EnrichesOrdersMenuItemsAndKitchenFeed()
    {
        var (_, item, order) = SeedPickedUpOrder();

        var submitHandler = new SubmitOrderFeedbackHandler(
            _accountRepo,
            _orderRepo,
            _feedbackRepo,
            TimeProvider.System,
            NullLogger<SubmitOrderFeedbackHandler>.Instance);

        var submitResult = await submitHandler.HandleAsync(new SubmitOrderFeedbackCommand("user-1", order.Id, 5, "Excelent!"));
        submitResult.IsSuccess.Should().BeTrue();
        submitResult.Value.Score.Should().Be(5);

        // Duplicate rejected
        var duplicate = await submitHandler.HandleAsync(new SubmitOrderFeedbackCommand("user-1", order.Id, 3, null));
        duplicate.IsFailure.Should().BeTrue();
        duplicate.Error!.Code.Should().Be("FeedbackAlreadyExists");

        // GetMyOrders includes hasFeedback + feedback
        var getOrders = new GetOrdersHandler(_orderRepo, NullLogger<GetOrdersHandler>.Instance);
        var myOrdersHandler = new GetMyOrdersHandler(_accountRepo, getOrders, NullLogger<GetMyOrdersHandler>.Instance, _feedbackRepo);
        var myOrders = await myOrdersHandler.HandleAsync(new GetMyOrdersQuery("user-1"));

        myOrders.IsSuccess.Should().BeTrue();
        myOrders.Value.Should().ContainSingle();
        myOrders.Value[0].HasFeedback.Should().BeTrue();
        myOrders.Value[0].Feedback!.Score.Should().Be(5);
        myOrders.Value[0].Feedback!.Comment.Should().Be("Excelent!");

        // GetMenuItems includes averageRating, ratingCount, dietaryTags
        var menuItemsHandler = new GetMenuItemsHandler(
            _menuItemRepo,
            _stockRepo,
            NullLogger<GetMenuItemsHandler>.Instance,
            _orderRepo,
            _feedbackRepo);
        var menuItems = await menuItemsHandler.HandleAsync(new GetMenuItemsQuery(null, DietaryTag: "vegan"));

        menuItems.IsSuccess.Should().BeTrue();
        menuItems.Value.Should().ContainSingle();
        menuItems.Value[0].Id.Should().Be(item.Id);
        menuItems.Value[0].AverageRating.Should().Be(5.0);
        menuItems.Value[0].RatingCount.Should().Be(1);
        menuItems.Value[0].DietaryTags.Should().Contain(DietaryTags.Vegan);

        // Kitchen feedback includes student & dish names
        var kitchenHandler = new GetKitchenFeedbackHandler(
            _feedbackRepo,
            _orderRepo,
            _studentRepo,
            _menuItemRepo,
            NullLogger<GetKitchenFeedbackHandler>.Instance);
        var kitchenFeed = await kitchenHandler.HandleAsync(new GetKitchenFeedbackQuery(10));

        kitchenFeed.IsSuccess.Should().BeTrue();
        kitchenFeed.Value.TotalCount.Should().Be(1);
        kitchenFeed.Value.AverageScore.Should().Be(5.0);
        kitchenFeed.Value.Items.Should().ContainSingle();
        kitchenFeed.Value.Items[0].StudentName.Should().Be("Maria Ionescu");
        kitchenFeed.Value.Items[0].MenuItemNames.Should().Equal("Tocăniță de legume");
    }
}
