using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.MenuItems;
using dotnet_campus_canteen.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IMenuItemRepository, InMemoryMenuItemRepository>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
  app.UseSwagger();
  app.UseSwaggerUI();
}

app.MapMenuItemEndpoints();

app.Run();
