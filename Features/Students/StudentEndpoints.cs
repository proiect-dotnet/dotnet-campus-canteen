using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.Orders.CancelOrder;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrderById;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;
using dotnet_campus_canteen.Features.Students.AddOrderToStudent;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.DeleteStudent;
using dotnet_campus_canteen.Features.Students.GetStudentById;
using dotnet_campus_canteen.Features.Students.GetStudentByPhoneNumber;
using dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;
using dotnet_campus_canteen.Features.Students.GetStudents;
using dotnet_campus_canteen.Features.Students.GetStudentsByLastName;
using dotnet_campus_canteen.Features.Students.RemoveOrderFromStudent;
using dotnet_campus_canteen.Features.Students.UpdateStudent;
using dotnet_campus_canteen.Features.Students.UpdateStudentFirstName;
using dotnet_campus_canteen.Features.Students.UpdateStudentLastName;
using dotnet_campus_canteen.Features.Students.UpdateStudentPhoneNumber;

namespace dotnet_campus_canteen.Features.Students;

public static class StudentEndpoints
{
  public static void MapStudentEndpoints(this IEndpointRouteBuilder app)
  {
    foreach (var prefix in new[] { "/student", "/api/v1/student" })
    {
      var root = app.MapGroup(prefix);

      // Student Account & Profile Management
      CreateStudentEndpoint.Map(root);
      GetStudentsEndpoint.Map(root);
      GetStudentByIdEndpoint.Map(root);
      GetStudentPenaltyStatusEndpoint.Map(root);
      GetStudentsByLastNameEndpoint.Map(root);
      GetStudentByPhoneNumberEndpoint.Map(root);
      UpdateStudentEndpoint.Map(root);
      DeleteStudentEndpoint.Map(root);
      UpdateStudentFirstNameEndpoint.Map(root);
      UpdateStudentLastNameEndpoint.Map(root);
      UpdateStudentPhoneNumberEndpoint.Map(root);
      AddOrderToStudentEndpoint.Map(root);
      RemoveOrderFromStudentEndpoint.Map(root);

      // Student Orders (placing and viewing orders)
      var orderGroup = root.MapGroup("/orders");
      CreateOrderEndpoint.Map(orderGroup);
      GetOrdersEndpoint.Map(orderGroup);
      GetOrderByIdEndpoint.Map(orderGroup);
      CancelOrderEndpoint.Map(orderGroup);
      RemoveIngredientFromOrderEndpoint.Map(orderGroup);
      GetOrderReadyTimeEndpoint.Map(orderGroup);

      // Student Menu & Daily Menus (browsing available food)
      var menuGroup = root.MapGroup("/menuitem");
      GetMenuItemsEndpoint.Map(menuGroup);
      GetMenuItemByIdEndpoint.Map(menuGroup);

      var dailyGroup = root.MapGroup("/dailymenus");
      GetDailyMenusEndpoint.Map(dailyGroup);
      GetDailyMenuByIdEndpoint.Map(dailyGroup);
      GetDailyMenuByDateEndpoint.Map(dailyGroup);
    }

    var studentsGroup = app.MapGroup("/api/v1/students");
    GetStudentPenaltyStatusEndpoint.Map(studentsGroup);
  }
}

