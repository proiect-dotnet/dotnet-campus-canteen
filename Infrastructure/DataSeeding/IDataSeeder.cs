namespace dotnet_campus_canteen.Infrastructure.DataSeeding;

public interface IDataSeeder
{
    Task SeedAsync(CampusCanteenDbContext db, DataSeederOptions? options = null, CancellationToken cancellationToken = default);
}
