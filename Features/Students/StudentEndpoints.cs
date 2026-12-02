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
using dotnet_campus_canteen.Features.Students.UpdateStudentAllergies;
using dotnet_campus_canteen.Features.Students.UpdateStudentFirstName;
using dotnet_campus_canteen.Features.Students.UpdateStudentLastName;
using dotnet_campus_canteen.Features.Students.UpdateStudentPhoneNumber;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Features.Students;

public static class StudentEndpoints
{
  public static void MapStudentEndpoints(this IEndpointRouteBuilder app)
  {
    const string v2StudentPrefix = "/api/v2/student";

    foreach (var prefix in new[] { "/student", "/api/v1/student", v2StudentPrefix })
    {
      // Authorization is applied to the v2 surface only. v1 ("/student",
      // "/api/v1/student") stays fully anonymous. The shared *Endpoint.Map
      // methods must never carry RequireAuthorization themselves; we apply it
      // on the v2 groups below so the v1 iterations are byte-for-byte anonymous.
      var isV2 = prefix == v2StudentPrefix;

      var root = app.MapGroup(prefix);

      // Student Account & Profile Management — v2 requires the StudentOnly policy.
      var accountGroup = isV2 ? root.MapGroup("").RequireAuthorization(AuthorizationPolicies.StudentOnly) : root;
      CreateStudentEndpoint.Map(accountGroup);
      GetStudentsEndpoint.Map(accountGroup);
      GetStudentByIdEndpoint.Map(accountGroup);
      GetStudentsByLastNameEndpoint.Map(accountGroup);
      GetStudentByPhoneNumberEndpoint.Map(accountGroup);
      UpdateStudentEndpoint.Map(accountGroup);
      DeleteStudentEndpoint.Map(accountGroup);
      UpdateStudentFirstNameEndpoint.Map(accountGroup);
      UpdateStudentLastNameEndpoint.Map(accountGroup);
      UpdateStudentPhoneNumberEndpoint.Map(accountGroup);
      UpdateStudentAllergiesEndpoint.Map(accountGroup);
      AddOrderToStudentEndpoint.Map(accountGroup);
      RemoveOrderFromStudentEndpoint.Map(accountGroup);

      // Student Orders (placing and viewing orders) — v2 requires StudentOnly.
      var orderGroup = root.MapGroup("/orders");
      if (isV2)
      {
        orderGroup.RequireAuthorization(AuthorizationPolicies.StudentOnly);
      }
      CreateOrderEndpoint.Map(orderGroup);
      GetOrdersEndpoint.Map(orderGroup);
      GetOrderByIdEndpoint.Map(orderGroup);
      CancelOrderEndpoint.Map(orderGroup);
      RemoveIngredientFromOrderEndpoint.Map(orderGroup);
      GetOrderReadyTimeEndpoint.Map(orderGroup);

      // Student Menu & Daily Menus (browsing available food) — read-only browse.
      // Per the design decision these require only the Authenticated policy on v2.
      var menuGroup = root.MapGroup("/menuitem");
      if (isV2)
      {
        menuGroup.RequireAuthorization(AuthorizationPolicies.Authenticated);
      }
      GetMenuItemsEndpoint.Map(menuGroup);
      GetMenuItemByIdEndpoint.Map(menuGroup);

      var dailyGroup = root.MapGroup("/dailymenus");
      if (isV2)
      {
        dailyGroup.RequireAuthorization(AuthorizationPolicies.Authenticated);
      }
      GetDailyMenusEndpoint.Map(dailyGroup);
      GetDailyMenuByIdEndpoint.Map(dailyGroup);
      GetDailyMenuByDateEndpoint.Map(dailyGroup);
    }

    var studentsGroup = app.MapGroup("/api/v1/students");
    GetStudentPenaltyStatusEndpoint.Map(studentsGroup);
  }
}
