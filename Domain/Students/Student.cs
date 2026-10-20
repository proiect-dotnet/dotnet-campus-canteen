namespace dotnet_campus_canteen.Domain.Students;

public class Student
{
  public Guid Id { get; init; }

  public string FirstName { get; private set; } = null!;

  public string LastName { get; private set; } = null!;

  public string PhoneNumber { get; private set; } = null!;

  private readonly List<Guid> _orderHistory = [];

  public IReadOnlyList<Guid> OrderHistory => _orderHistory.AsReadOnly();

  public Student(Guid id, string firstName, string lastName, string phoneNumber)
  {
    Id = id;
    SetFirstName(firstName);
    SetLastName(lastName);
    SetPhoneNumber(phoneNumber);
  }

  public void SetFirstName(string firstName)
  {
    if (string.IsNullOrWhiteSpace(firstName))
    {
      throw new InvalidStudentNameException($"Can't set Student.FirstName to a blank string | Provided FirstName: {firstName}");
    }

    FirstName = firstName;
  }

  public void SetLastName(string lastName)
  {
    if (string.IsNullOrWhiteSpace(lastName))
    {
      throw new InvalidStudentNameException($"Can't set Student.LastName to a blank string | Provided LastName: {lastName}");
    }

    LastName = lastName;
  }

  public void SetPhoneNumber(string phoneNumber)
  {
    if (string.IsNullOrWhiteSpace(phoneNumber))
    {
      throw new InvalidStudentPhoneNumberException($"Can't set Student.PhoneNumber to a blank string | Provided PhoneNumber: {phoneNumber}");
    }

    PhoneNumber = phoneNumber;
  }

  public bool AddOrder(Guid orderId)
  {
    if (_orderHistory.Contains(orderId))
    {
      return false;
    }

    _orderHistory.Add(orderId);

    return true;
  }

  public bool RemoveOrder(Guid orderId)
  {
    if (!_orderHistory.Contains(orderId))
    {
      return false;
    }

    _orderHistory.Remove(orderId);

    return true;
  }
}
