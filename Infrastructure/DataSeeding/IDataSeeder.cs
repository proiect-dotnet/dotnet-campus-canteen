namespace dotnet_campus_canteen.Infrastructure.DataSeeding;

public interface IDataSeeder
{
    Task SeedAsync(AppDbContext db, DataSeederOptions? options = null, CancellationToken cancellationToken = default);
}
