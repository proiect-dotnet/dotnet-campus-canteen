using System.Security.Cryptography;
using System.Text;
using dotnet_campus_canteen.Infrastructure.Encryption;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Primitives;

namespace dotnet_campus_canteen.Tests.Infrastructure.Encryption;

public sealed class AesEncryptionServiceTests
{
  private readonly AesEncryptionService _service = new();

  [Fact]
  public void Given_PlainText_When_EncryptedThenDecrypted_Then_ReturnsOriginal()
  {
    // Arrange
    const string plainText = "+40712345678";

    // Act
    var cipherText = _service.Encrypt(plainText);
    var roundTripped = _service.Decrypt(cipherText);

    // Assert
    roundTripped.Should().Be(plainText);
  }

  [Theory]
  [InlineData("not base64 at all !!!")]
  [InlineData("value with spaces")]
  public void Given_InputThatIsNotValidBase64_When_Decrypted_Then_ThrowsInvalidOperationException(string input)
  {
    // Act
    var act = () => _service.Decrypt(input);

    // Assert
    act.Should().Throw<InvalidOperationException>()
      .WithInnerException<FormatException>();
  }

  [Theory]
  [InlineData("")]
  [InlineData("AAAAAAAAAAA=")] // 8 valid base64 bytes, shorter than the 16-byte IV header
  public void Given_ValidBase64TooShortForIv_When_Decrypted_Then_ThrowsInvalidOperationException(string input)
  {
    // Act
    var act = () => _service.Decrypt(input);

    // Assert
    act.Should().Throw<InvalidOperationException>()
      .WithMessage("*too short*");
  }

  [Fact]
  public void Given_WrongKeyCiphertext_When_Decrypted_Then_ThrowsInvalidOperationException()
  {
    // Arrange: encrypt with one key, attempt to decrypt with a different key.
    var otherAesKey = Convert.FromHexString(
      "00112233445566778899AABBCCDDEEFF00112233445566778899AABBCCDDEEFF");
    var otherHmacKey = new byte[64];
    var otherService = new AesEncryptionService(otherAesKey, otherHmacKey);

    var cipherText = otherService.Encrypt("secret");

    // Act
    var act = () => _service.Decrypt(cipherText);

    // Assert: the AES/PKCS7 integrity check fails with a CryptographicException underneath.
    act.Should().Throw<InvalidOperationException>()
      .WithInnerException<CryptographicException>();
  }

  [Fact]
  public void Given_Null_When_Decrypted_Then_ThrowsArgumentNullException()
  {
    // Act
    var act = () => _service.Decrypt(null!);

    // Assert
    act.Should().Throw<ArgumentNullException>();
  }

  [Fact]
  public void Given_DevelopmentEnvironmentWithoutKeys_When_Constructed_Then_FallsBackToDefaultsAndRoundTrips()
  {
    // Arrange
    var configuration = new ConfigurationBuilder().Build();
    var environment = new FakeHostEnvironment("Development");

    // Act
    var service = new AesEncryptionService(configuration, environment);

    // Assert: defaults are usable, so a round-trip works.
    service.Decrypt(service.Encrypt("hello")).Should().Be("hello");
  }

  [Fact]
  public void Given_TestingEnvironmentWithoutKeys_When_Constructed_Then_FallsBackToDefaults()
  {
    // Arrange
    var configuration = new ConfigurationBuilder().Build();
    var environment = new FakeHostEnvironment("Testing");

    // Act
    var act = () => new AesEncryptionService(configuration, environment);

    // Assert
    act.Should().NotThrow();
  }

  [Fact]
  public void Given_ProductionEnvironmentWithoutKeys_When_Constructed_Then_ThrowsInvalidOperationException()
  {
    // Arrange
    var configuration = new ConfigurationBuilder().Build();
    var environment = new FakeHostEnvironment("Production");

    // Act
    var act = () => new AesEncryptionService(configuration, environment);

    // Assert
    act.Should().Throw<InvalidOperationException>()
      .WithMessage("*Encryption:Key*must be configured*");
  }

  [Fact]
  public void Given_ProductionEnvironmentWithConfiguredKeys_When_Constructed_Then_Succeeds()
  {
    // Arrange: 32-byte AES key and 64-byte HMAC key, supplied as hex.
    var configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        ["Encryption:Key"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        ["Encryption:HmacKey"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(64)),
      })
      .Build();
    var environment = new FakeHostEnvironment("Production");

    // Act
    var service = new AesEncryptionService(configuration, environment);

    // Assert
    service.Decrypt(service.Encrypt("hello")).Should().Be("hello");
  }

  private sealed class FakeHostEnvironment : IHostEnvironment
  {
    public FakeHostEnvironment(string environmentName)
    {
      EnvironmentName = environmentName;
    }

    public string EnvironmentName { get; set; }
    public string ApplicationName { get; set; } = "Tests";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
  }
}
