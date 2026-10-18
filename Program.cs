using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.DailyMenus;
using dotnet_campus_canteen.Features.MenuItems;
using dotnet_campus_canteen.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IMenuItemRepository, InMemoryMenuItemRepository>();
builder.Services.AddSingleton<IDailyMenuRepository, InMemoryDailyMenuRepository>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
  app.UseSwagger();
  app.UseSwaggerUI();
}

app.MapMenuItemEndpoints();
app.MapDailyMenuEndpoints();

app.Run();
