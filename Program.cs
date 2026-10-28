using dotnet_campus_canteen.Features;
using dotnet_campus_canteen.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.InitDatabaseConnections(builder.Configuration);
builder.Services.AddFeatureHandlers();

var app = builder.Build();

app.InitializeDatabase();

if (app.Environment.IsDevelopment())
{
  app.UseSwagger();
  app.UseSwaggerUI();
}

app.MapEndpoints();

app.Run();

public partial class Program {}
