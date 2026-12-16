using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Domain.Students;

namespace dotnet_campus_canteen.Tests.TestDoubles;

public sealed class FakeMenuItemRepository : IMenuItemRepository
{
    public List<MenuItem> Items { get; } = [];
    public Result AddResult { get; set; } = Result.Success();
    public Result UpdateResult { get; set; } = Result.Success();
    public Result DeleteResult { get; set; } = Result.Success();

    public Task<Result> AddAsync(MenuItem item)
    {
        if (AddResult.IsSuccess)
        {
            Items.Add(item);
        }

        return Task.FromResult(AddResult);
    }

    public Task<MenuItem?> GetByIdAsync(Guid id) =>
        Task.FromResult(Items.SingleOrDefault(item => item.Id == id));

    public Task<IReadOnlyList<MenuItem>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<MenuItem>>(Items.ToList());

    public Task<IReadOnlyList<MenuItem>> GetByIdsAsync(IReadOnlyCollection<Guid> ids) =>
        Task.FromResult<IReadOnlyList<MenuItem>>(Items.Where(item => ids.Contains(item.Id)).ToList());

    public Task<Result> UpdateAsync(MenuItem item)
    {
        return Task.FromResult(UpdateResult);
    }

    public Task<Result> DeleteAsync(Guid id)
    {
        if (DeleteResult.IsSuccess)
        {
            Items.RemoveAll(item => item.Id == id);
        }

        return Task.FromResult(DeleteResult);
    }
}

public sealed class FakeDailyMenuRepository : IDailyMenuRepository
{
    public List<DailyMenu> Menus { get; } = [];
    public Result AddResult { get; set; } = Result.Success();
    public Result UpdateResult { get; set; } = Result.Success();
    public Result DeleteResult { get; set; } = Result.Success();

    public Task<Result> AddAsync(DailyMenu item)
    {
        if (AddResult.IsSuccess)
        {
            Menus.Add(item);
        }

        return Task.FromResult(AddResult);
    }

    public Task<DailyMenu?> GetByIdAsync(Guid id) =>
        Task.FromResult(Menus.SingleOrDefault(menu => menu.Id == id));

    public Task<DailyMenu?> GetByDateAsync(DateOnly date) =>
        Task.FromResult(Menus.SingleOrDefault(menu => menu.MenuDate == date));

    public Task<IReadOnlyList<DailyMenu>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<DailyMenu>>(Menus.ToList());

    public Task<Result> UpdateAsync(DailyMenu item) =>
        Task.FromResult(UpdateResult);

    public Task<Result> DeleteAsync(Guid id)
    {
        if (DeleteResult.IsSuccess)
        {
            Menus.RemoveAll(menu => menu.Id == id);
        }

        return Task.FromResult(DeleteResult);
    }
}

public sealed class FakeStockRepository : IStockRepository
{
    private readonly Dictionary<Ingredient, int> _stocks = [];
    private readonly Dictionary<Ingredient, decimal> _prices = [];

    // Test helpers for Arrange / Assert (not part of IStockRepository)
    public int GetStock(Ingredient ingredient) =>
        _stocks.TryGetValue(ingredient, out var quantity) ? quantity : 0;

    public void SetStock(Ingredient ingredient, int quantity) =>
        _stocks[ingredient] = quantity;

    public Task<IReadOnlyDictionary<Ingredient, int>> GetAllStocksAsync() =>
        Task.FromResult<IReadOnlyDictionary<Ingredient, int>>(new Dictionary<Ingredient, int>(_stocks));

    public Task SetStockAsync(Ingredient ingredient, int quantity)
    {
        SetStock(ingredient, quantity);
        return Task.CompletedTask;
    }

    public Task AddStockAsync(Ingredient ingredient, int quantity)
    {
        _stocks[ingredient] = GetStock(ingredient) + quantity;
        return Task.CompletedTask;
    }

    public Task<Result> DeductStocksAsync(IReadOnlyDictionary<Ingredient, int> requiredStocks)
    {
        foreach (var (ing, needed) in requiredStocks)
        {
            var available = GetStock(ing);
            if (available < needed)
            {
                return Task.FromResult(Result.Failure(new Error("InsufficientStock", $"Not enough stock for ingredient '{ing}'. Required: {needed}, Available: {available}")));
            }
        }

        foreach (var (ing, needed) in requiredStocks)
        {
            _stocks[ing] = GetStock(ing) - needed;
        }

        return Task.FromResult(Result.Success());
    }

    public Task<IReadOnlyDictionary<Ingredient, decimal>> GetAllPricesAsync() =>
        Task.FromResult<IReadOnlyDictionary<Ingredient, decimal>>(new Dictionary<Ingredient, decimal>(_prices));
}

public sealed class FakeStudentRepository : IStudentRepository
{
    public List<Student> Students { get; } = [];

    public Task<Result> AddAsync(Student student)
    {
        Students.Add(student);
        return Task.FromResult(Result.Success());
    }

    public Task<bool> ExistsAsync(Guid id) =>
        Task.FromResult(Students.Any(student => student.Id == id));

    public Task<Student?> GetByIdAsync(Guid id) =>
        Task.FromResult(Students.SingleOrDefault(student => student.Id == id));

    public Task<IReadOnlyList<Student>> GetByLastNameAsync(string lastName) =>
        Task.FromResult<IReadOnlyList<Student>>(Students.Where(student => student.LastName == lastName).ToList());

    public Task<Student?> GetByPhoneNumberAsync(string phoneNumber) =>
        Task.FromResult(Students.SingleOrDefault(student => student.PhoneNumber == phoneNumber));

    public Task<IReadOnlyList<Student>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<Student>>(Students.ToList());

    public Task<Result> UpdateAsync(Student student) =>
        Task.FromResult(Result.Success());

    public Task<Result> DeleteAsync(Guid id)
    {
        Students.RemoveAll(student => student.Id == id);
        return Task.FromResult(Result.Success());
    }
}

public sealed class FakeOrderRepository : IOrderRepository
{
    public List<Order> Orders { get; } = [];
    public Result UpdateResult { get; set; } = Result.Success();

    public Task<Result> AddAsync(Order order)
    {
        Orders.Add(order);
        return Task.FromResult(Result.Success());
    }

    public Task<Order?> GetByIdAsync(Guid id) =>
        Task.FromResult(Orders.SingleOrDefault(order => order.Id == id));

    public Task<IReadOnlyList<Order>> GetByStudentIdAsync(Guid studentId) =>
        Task.FromResult<IReadOnlyList<Order>>(Orders.Where(order => order.StudentId == studentId).ToList());

    public Task<IReadOnlyList<Order>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<Order>>(Orders.ToList());

    public Task<IReadOnlyList<Order>> GetByStatusesAsync(IReadOnlyCollection<OrderStatus> statuses) =>
        Task.FromResult<IReadOnlyList<Order>>(Orders.Where(order => statuses.Contains(order.Status)).ToList());

    public Task<Result> UpdateAsync(Order order) =>
        Task.FromResult(UpdateResult);

    public Task<Result> DeleteAsync(Guid id)
    {
        Orders.RemoveAll(order => order.Id == id);
        return Task.FromResult(Result.Success());
    }
}

public sealed class FakePaymentRepository : IPaymentRepository
{
    public List<Payment> Payments { get; } = [];
    public Result AddResult { get; set; } = Result.Success();
    public Result UpdateResult { get; set; } = Result.Success();

    public Task<Result> AddAsync(Payment payment)
    {
        if (AddResult.IsSuccess)
        {
            Payments.Add(payment);
        }

        return Task.FromResult(AddResult);
    }

    public Task<Payment?> GetByOrderIdAsync(Guid orderId) =>
        Task.FromResult(Payments.SingleOrDefault(p => p.OrderId == orderId));

    public Task<Payment?> GetByProviderReferenceAsync(string providerReference) =>
        Task.FromResult(Payments.SingleOrDefault(p => p.ProviderReference == providerReference));

    public Task<Result> UpdateAsync(Payment payment) =>
        Task.FromResult(UpdateResult);
}
