using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Domain.Students;

public class Student
{
  public Guid Id { get; init; }

  public string FirstName { get; private set; } = null!;

  public string LastName { get; private set; } = null!;

  public string PhoneNumber { get; private set; } = null!;

  private readonly List<Guid> _orderHistory = [];

  public IReadOnlyList<Guid> OrderHistory => _orderHistory.AsReadOnly();

  private readonly List<Allergen> _allergies = [];

  public IReadOnlyCollection<Allergen> Allergies => _allergies.AsReadOnly();

  private readonly List<string> _customAllergies = [];

  public IReadOnlyCollection<string> CustomAllergies => _customAllergies.AsReadOnly();

  private Student()
  {
  }

  private Student(
    Guid id,
    string firstName,
    string lastName,
    string phoneNumber,
    IEnumerable<Allergen>? allergies = null,
    IEnumerable<string>? customAllergies = null)
  {
    Id = id;
    FirstName = firstName;
    LastName = lastName;
    PhoneNumber = phoneNumber;
    if (allergies is not null)
    {
      _allergies.AddRange(allergies.Distinct());
    }
    if (customAllergies is not null)
    {
      _customAllergies.AddRange(customAllergies);
    }
  }

  public static Result<Student> Create(
    Guid id,
    string firstName,
    string lastName,
    string phoneNumber,
    IReadOnlyCollection<Allergen>? allergies = null,
    IReadOnlyCollection<string>? customAllergies = null)
  {
    var fnValidation = ValidateFirstName(firstName);
    if (fnValidation.IsFailure)
    {
      return Result.Failure<Student>(fnValidation.Error!);
    }

    var lnValidation = ValidateLastName(lastName);
    if (lnValidation.IsFailure)
    {
      return Result.Failure<Student>(lnValidation.Error!);
    }

    var pnValidation = ValidatePhoneNumber(phoneNumber);
    if (pnValidation.IsFailure)
    {
      return Result.Failure<Student>(pnValidation.Error!);
    }

    if (allergies is not null)
    {
      var allergyValidation = ValidateAllergies(allergies);
      if (allergyValidation.IsFailure)
      {
        return Result.Failure<Student>(allergyValidation.Error!);
      }
    }

    var customValidation = CustomAllergenRules.NormalizeAndValidate(customAllergies);
    if (customValidation.IsFailure)
    {
      return Result.Failure<Student>(customValidation.Error!);
    }

    return Result.Success(new Student(id, firstName, lastName, phoneNumber, allergies, customValidation.Value));
  }

  public Result SetFirstName(string firstName)
  {
    var validation = ValidateFirstName(firstName);
    if (validation.IsFailure)
    {
      return validation;
    }

    FirstName = firstName;
    return Result.Success();
  }

  public Result SetLastName(string lastName)
  {
    var validation = ValidateLastName(lastName);
    if (validation.IsFailure)
    {
      return validation;
    }

    LastName = lastName;
    return Result.Success();
  }

  public Result SetPhoneNumber(string phoneNumber)
  {
    var validation = ValidatePhoneNumber(phoneNumber);
    if (validation.IsFailure)
    {
      return validation;
    }

    PhoneNumber = phoneNumber;
    return Result.Success();
  }

  public Result SetAllergies(IEnumerable<Allergen> allergies)
  {
    var validation = ValidateAllergies(allergies);
    if (validation.IsFailure)
    {
      return validation;
    }

    _allergies.Clear();
    _allergies.AddRange(allergies.Distinct());
    return Result.Success();
  }

  public Result AddAllergy(Allergen allergy)
  {
    if (!Enum.IsDefined(allergy))
    {
      return Result.Failure(new Error("InvalidAllergen", $"Invalid allergen value: {allergy}"));
    }

    if (!_allergies.Contains(allergy))
    {
      _allergies.Add(allergy);
    }

    return Result.Success();
  }

  public bool RemoveAllergy(Allergen allergy)
  {
    return _allergies.Remove(allergy);
  }

  public Result SetCustomAllergies(IEnumerable<string>? customAllergies)
  {
    var validation = CustomAllergenRules.NormalizeAndValidate(customAllergies);
    if (validation.IsFailure)
    {
      return validation;
    }

    _customAllergies.Clear();
    _customAllergies.AddRange(validation.Value);
    return Result.Success();
  }

  public static Result ValidateAllergies(IEnumerable<Allergen>? allergies)
  {
    if (allergies is null)
    {
      return Result.Failure(new Error("InvalidStudentAllergies", "Allergies collection cannot be null."));
    }

    foreach (var allergy in allergies)
    {
      if (!Enum.IsDefined(allergy))
      {
        return Result.Failure(new Error("InvalidAllergen", $"Invalid allergen value: {allergy}"));
      }
    }

    return Result.Success();
  }

  public static Result ValidateFirstName(string firstName)
  {
    if (string.IsNullOrWhiteSpace(firstName))
    {
      return Result.Failure(new Error("InvalidStudentName", $"Can't set Student.FirstName to a blank string | Provided FirstName: {firstName}"));
    }

    return Result.Success();
  }

  public static Result ValidateLastName(string lastName)
  {
    if (string.IsNullOrWhiteSpace(lastName))
    {
      return Result.Failure(new Error("InvalidStudentName", $"Can't set Student.LastName to a blank string | Provided LastName: {lastName}"));
    }

    return Result.Success();
  }

  public static Result ValidatePhoneNumber(string phoneNumber)
  {
    if (string.IsNullOrWhiteSpace(phoneNumber))
    {
      return Result.Failure(new Error("InvalidStudentPhoneNumber", $"Can't set Student.PhoneNumber to a blank string | Provided PhoneNumber: {phoneNumber}"));
    }

    return Result.Success();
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

  public StudentPenaltyStatus GetPenaltyStatus(IEnumerable<Order> orders, TimeProvider timeProvider)
  {
    ArgumentNullException.ThrowIfNull(orders);
    return NoShowPenaltyPolicy.Evaluate(orders.Where(o => o.StudentId == Id), timeProvider);
  }

  public Result EnsureEligibleForOrder(IEnumerable<Order> orders, TimeProvider timeProvider)
  {
    if (orders is null)
    {
      return Result.Failure(new Error("InvalidNoShowHistory", "Order history cannot be null"));
    }

    return NoShowPenaltyPolicy.EnsureStudentCanPlaceOrder(orders.Where(o => o.StudentId == Id), timeProvider);
  }
}
