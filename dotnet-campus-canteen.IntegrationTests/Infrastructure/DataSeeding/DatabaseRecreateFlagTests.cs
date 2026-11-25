using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Infrastructure.DataSeeding;

public class DatabaseRecreateFlagTests : IDisposable
{
    private readonly string _dbPath;
    private readonly string _connectionString;

    public DatabaseRecreateFlagTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"test_recreate_{Guid.NewGuid():N}.db");
        _connectionString = $"Data Source={_dbPath}";
    }

    public void Dispose()
    {
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { /* best effort cleanup */ }
        }
    }

    private WebApplication BuildTestApp()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddDbContext<CampusCanteenDbContext>(opts => opts.UseSqlite(_connectionString));
        builder.Services.AddScoped<IDataSeeder, DataSeeder>();
        return builder.Build();
    }

    [Fact]
    public async Task Given_NoRecreateFlag_When_InitializeDatabaseAsync_Then_PreservesExistingData()
    {
        // Arrange: create initial db and add a specific student
        var app1 = BuildTestApp();
        await app1.InitializeDatabaseAsync(Array.Empty<string>());

        using (var scope = app1.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
            var student = Student.Create(Guid.NewGuid(), "Preserved", "Student", "+1-555-1111").Value;
            db.Students.Add(student);
            await db.SaveChangesAsync();
        }

        // Act: Run initialization again without --recreate-db flag
        var app2 = BuildTestApp();
        await app2.InitializeDatabaseAsync(Array.Empty<string>());

        // Assert: Existing student must still be in the database
        using (var scope = app2.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
            var found = await db.Students.FirstOrDefaultAsync(s => s.FirstName == "Preserved" && s.LastName == "Student");
            found.Should().NotBeNull();
            found!.PhoneNumber.Should().Be("+1-555-1111");
        }
    }

    [Fact]
    public async Task Given_RecreateFlag_When_InitializeDatabaseAsync_Then_WipesAndSeedsFreshData()
    {
        // Arrange: create initial db and add a specific student
        var app1 = BuildTestApp();
        await app1.InitializeDatabaseAsync(Array.Empty<string>());

        using (var scope = app1.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
            var student = Student.Create(Guid.NewGuid(), "Old", "Student", "+1-555-9999").Value;
            db.Students.Add(student);
            await db.SaveChangesAsync();
        }

        // Act: Run initialization with --recreate-db flag
        var app2 = BuildTestApp();
        await app2.InitializeDatabaseAsync(new[] { "--recreate-db" });

        // Assert: Old student is gone, and fresh seeded data is present
        using (var scope = app2.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
            var oldStudent = await db.Students.FirstOrDefaultAsync(s => s.FirstName == "Old");
            oldStudent.Should().BeNull();

            var studentCount = await db.Students.CountAsync();
            studentCount.Should().BeGreaterThan(0);

            var menuItemCount = await db.MenuItems.CountAsync();
            menuItemCount.Should().BeGreaterThan(0);

            var orderCount = await db.Orders.CountAsync();
            orderCount.Should().BeGreaterThan(0);
        }
    }
}
