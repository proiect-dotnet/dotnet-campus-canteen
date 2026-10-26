using dotnet_campus_canteen.Features.Students.AddOrderToStudent;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.DeleteStudent;
using dotnet_campus_canteen.Features.Students.GetStudentById;
using dotnet_campus_canteen.Features.Students.GetStudentByPhoneNumber;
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
    var group = app.MapGroup("/api/v1/student");

    CreateStudentEndpoint.Map(group);
    GetStudentsEndpoint.Map(group);
    GetStudentByIdEndpoint.Map(group);
    GetStudentsByLastNameEndpoint.Map(group);
    GetStudentByPhoneNumberEndpoint.Map(group);
    UpdateStudentEndpoint.Map(group);
    DeleteStudentEndpoint.Map(group);
    UpdateStudentFirstNameEndpoint.Map(group);
    UpdateStudentLastNameEndpoint.Map(group);
    UpdateStudentPhoneNumberEndpoint.Map(group);
    AddOrderToStudentEndpoint.Map(group);
    RemoveOrderFromStudentEndpoint.Map(group);
  }
}
