using FluentAssertions;
using dotnet_campus_canteen.Domain.Students;

namespace dotnet_campus_canteen.Tests.Domain.Students;

public sealed class StudentTests
{
    [Fact]
    public void Given_ValidDetails_When_CreatingStudent_Then_ReturnsStudent()
    {
        var result = Student.Create(Guid.NewGuid(), "Ada", "Lovelace", "0700000000");

        result.IsSuccess.Should().BeTrue();
        result.Value.FirstName.Should().Be("Ada");
        result.Value.LastName.Should().Be("Lovelace");
        result.Value.PhoneNumber.Should().Be("0700000000");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Given_BlankFirstName_When_CreatingStudent_Then_ReturnsNameFailure(string? firstName)
    {
        var result = Student.Create(Guid.NewGuid(), firstName!, "Lovelace", "0700000000");

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidStudentName");
    }

    [Fact]
    public void Given_BlankPhoneNumber_When_CreatingStudent_Then_ReturnsPhoneFailure()
    {
        var result = Student.Create(Guid.NewGuid(), "Ada", "Lovelace", "");

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidStudentPhoneNumber");
    }

    [Fact]
    public void Given_ValidNewValues_When_UpdatingStudent_Then_ChangesDetails()
    {
        var student = Student.Create(Guid.NewGuid(), "Ada", "Lovelace", "0700000000").Value;

        var firstNameResult = student.SetFirstName("Grace");
        var lastNameResult = student.SetLastName("Hopper");
        var phoneResult = student.SetPhoneNumber("0711111111");

        firstNameResult.IsSuccess.Should().BeTrue();
        lastNameResult.IsSuccess.Should().BeTrue();
        phoneResult.IsSuccess.Should().BeTrue();
        student.FirstName.Should().Be("Grace");
        student.LastName.Should().Be("Hopper");
        student.PhoneNumber.Should().Be("0711111111");
    }

    [Fact]
    public void Given_OrderNotInHistory_When_RemovingOrder_Then_ReturnsFalse()
    {
        var student = Student.Create(Guid.NewGuid(), "Ada", "Lovelace", "0700000000").Value;

        var removed = student.RemoveOrder(Guid.NewGuid());

        removed.Should().BeFalse();
    }

    [Fact]
    public void Given_OrderInHistory_When_AddingAgain_Then_ReturnsFalse()
    {
        var student = Student.Create(Guid.NewGuid(), "Ada", "Lovelace", "0700000000").Value;
        var orderId = Guid.NewGuid();
        student.AddOrder(orderId);

        var added = student.AddOrder(orderId);

        added.Should().BeFalse();
    }
}
