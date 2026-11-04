using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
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

    public int GetStock(Ingredient ingredient) =>
        _stocks.TryGetValue(ingredient, out var quantity) ? quantity : 0;

    public IReadOnlyDictionary<Ingredient, int> GetAllStocks() =>
        new Dictionary<Ingredient, int>(_stocks);

    public void SetStock(Ingredient ingredient, int quantity) =>
        _stocks[ingredient] = quantity;

    public void AddStock(Ingredient ingredient, int quantity) =>
        _stocks[ingredient] = GetStock(ingredient) + quantity;

    public bool TryDeductStock(Ingredient ingredient, int quantity)
    {
        if (GetStock(ingredient) < quantity)
        {
            return false;
        }

        _stocks[ingredient] = GetStock(ingredient) - quantity;
        return true;
    }

    public bool TryDeductStocks(
        IReadOnlyDictionary<Ingredient, int> requiredStocks,
        out Ingredient missingIngredient,
        out int availableQuantity)
    {
        foreach (var (ing, needed) in requiredStocks)
        {
            var available = GetStock(ing);
            if (available < needed)
            {
                missingIngredient = ing;
                availableQuantity = available;
                return false;
            }
        }

        foreach (var (ing, needed) in requiredStocks)
        {
            _stocks[ing] = GetStock(ing) - needed;
        }

        missingIngredient = default;
        availableQuantity = 0;
        return true;
    }

    public decimal GetPrice(Ingredient ingredient) =>
        _prices.TryGetValue(ingredient, out var price) ? price : 0m;

    public IReadOnlyDictionary<Ingredient, decimal> GetAllPrices() =>
        new Dictionary<Ingredient, decimal>(_prices);

    public void SetPrice(Ingredient ingredient, decimal price) =>
        _prices[ingredient] = price;
}

public sealed class FakeStudentRepository : IStudentRepository
{
    public List<Student> Students { get; } = [];

    public Task<Result> AddAsync(Student student)
    {
        Students.Add(student);
        return Task.FromResult(Result.Success());
    }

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

    public Task<Result> UpdateAsync(Order order) =>
        Task.FromResult(Result.Success());

    public Task<Result> DeleteAsync(Guid id)
    {
        Orders.RemoveAll(order => order.Id == id);
        return Task.FromResult(Result.Success());
    }
}
