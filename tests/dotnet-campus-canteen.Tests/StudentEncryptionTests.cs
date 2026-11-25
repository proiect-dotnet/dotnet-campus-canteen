using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Encryption;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests;

public class StudentEncryptionTests : IDisposable
{
  private readonly SqliteConnection _connection;
  private readonly DbContextOptions<CampusCanteenDbContext> _contextOptions;
  private readonly IEncryptionService _encryptionService;

  public StudentEncryptionTests()
  {
    _connection = new SqliteConnection("Data Source=:memory:");
    _connection.Open();

    _contextOptions = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(_connection)
      .Options;

    using var context = new CampusCanteenDbContext(_contextOptions);
    context.Database.EnsureCreated();

    _encryptionService = new AesEncryptionService();
  }

  public void Dispose()
  {
    _connection.Dispose();
  }

  [Fact]
  public void Given_SamePhoneNumber_When_EncryptedMultipleTimes_Then_ProducesDifferentCiphertexts()
  {
    // Arrange
    const string phoneNumber = "+40712345678";

    // Act
    var ciphertext1 = _encryptionService.Encrypt(phoneNumber);
    var ciphertext2 = _encryptionService.Encrypt(phoneNumber);

    // Assert
    ciphertext1.Should().NotBeNullOrWhiteSpace();
    ciphertext2.Should().NotBeNullOrWhiteSpace();
    ciphertext1.Should().NotBe(ciphertext2);

    _encryptionService.Decrypt(ciphertext1).Should().Be(phoneNumber);
    _encryptionService.Decrypt(ciphertext2).Should().Be(phoneNumber);
  }

  [Fact]
  public async Task Given_SavedStudent_When_QueriedWithRawSql_Then_PhoneNumberIsEncryptedCiphertextAndHashIsPopulated()
  {
    // Arrange
    using var context = new CampusCanteenDbContext(_contextOptions);
    var repository = new SqliteStudentRepository(context, _encryptionService);

    var studentId = Guid.NewGuid();
    const string plainPhone = "+40712345678";
    var student = Student.Create(studentId, "John", "Doe", plainPhone).Value;

    var addResult = await repository.AddAsync(student);
    addResult.IsSuccess.Should().BeTrue();

    // Act
    using var command = _connection.CreateCommand();
    command.CommandText = "SELECT PhoneNumber, PhoneNumberHash FROM Students WHERE Id = @id COLLATE NOCASE";
    command.Parameters.AddWithValue("@id", studentId.ToString());

    using var reader = await command.ExecuteReaderAsync();
    var hasRow = await reader.ReadAsync();

    // Assert
    hasRow.Should().BeTrue();
    var storedPhoneNumber = reader.GetString(0);
    var storedHash = reader.GetString(1);

    storedPhoneNumber.Should().NotBe(plainPhone);
    storedPhoneNumber.Should().NotBeNullOrWhiteSpace();
    _encryptionService.Decrypt(storedPhoneNumber).Should().Be(plainPhone);

    var expectedHash = _encryptionService.ComputePhoneHash(plainPhone);
    storedHash.Should().Be(expectedHash);
  }

  [Fact]
  public async Task Given_SavedStudent_When_QueriedViaRepositoryGetByPhoneNumber_Then_FindsStudentUsingIndexAndReturnsPlaintext()
  {
    // Arrange
    using var context = new CampusCanteenDbContext(_contextOptions);
    var repository = new SqliteStudentRepository(context, _encryptionService);

    var studentId = Guid.NewGuid();
    const string plainPhone = "+40722334455";
    var student = Student.Create(studentId, "Alice", "Smith", plainPhone).Value;

    var addResult = await repository.AddAsync(student);
    addResult.IsSuccess.Should().BeTrue();

    // Act
    using var queryContext = new CampusCanteenDbContext(_contextOptions);
    var queryRepo = new SqliteStudentRepository(queryContext, _encryptionService);
    var foundStudent = await queryRepo.GetByPhoneNumberAsync(plainPhone);

    // Assert
    foundStudent.Should().NotBeNull();
    foundStudent!.Id.Should().Be(studentId);
    foundStudent.FirstName.Should().Be("Alice");
    foundStudent.LastName.Should().Be("Smith");
    foundStudent.PhoneNumber.Should().Be(plainPhone);
  }

  [Fact]
  public async Task Given_SavedStudent_When_QueriedViaGetById_Then_PhoneNumberIsDecryptedInPlaintext()
  {
    // Arrange
    using var context = new CampusCanteenDbContext(_contextOptions);
    var repository = new SqliteStudentRepository(context, _encryptionService);

    var studentId = Guid.NewGuid();
    const string plainPhone = "+40799887766";
    var student = Student.Create(studentId, "Bob", "Johnson", plainPhone).Value;

    var addResult = await repository.AddAsync(student);
    addResult.IsSuccess.Should().BeTrue();

    // Act
    using var queryContext = new CampusCanteenDbContext(_contextOptions);
    var queryRepo = new SqliteStudentRepository(queryContext, _encryptionService);
    var foundStudent = await queryRepo.GetByIdAsync(studentId);

    // Assert
    foundStudent.Should().NotBeNull();
    foundStudent!.Id.Should().Be(studentId);
    foundStudent.FirstName.Should().Be("Bob");
    foundStudent.LastName.Should().Be("Johnson");
    foundStudent.PhoneNumber.Should().Be(plainPhone);
  }
}
