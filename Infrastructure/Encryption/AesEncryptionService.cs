using System.Security.Cryptography;
using System.Text;

namespace dotnet_campus_canteen.Infrastructure.Encryption;

public class AesEncryptionService : IEncryptionService
{
  // 256-bit (32 bytes) AES default key for stable test/fallback execution
  private static readonly byte[] DefaultAesKey =
    Convert.FromHexString("0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF");

  // Dedicated HMAC-SHA256 secret key (64 bytes) for blind indexing
  private static readonly byte[] DefaultHmacKey =
    Convert.FromHexString("FEDCBA9876543210FEDCBA9876543210FEDCBA9876543210FEDCBA9876543210FEDCBA9876543210FEDCBA9876543210FEDCBA9876543210FEDCBA9876543210");

  private readonly byte[] _aesKey;
  private readonly byte[] _hmacKey;

  public static AesEncryptionService Instance { get; } = new();

  public AesEncryptionService()
    : this((IConfiguration?)null, null)
  {
  }

  [ActivatorUtilitiesConstructor]
  public AesEncryptionService(IConfiguration? configuration, IHostEnvironment? environment = null)
    : this(
        ResolveKey(
          configuration?["Encryption:Key"],
          DefaultAesKey,
          32,
          "Encryption:Key",
          requireConfigured: IsStrictEnvironment(environment)),
        ResolveKey(
          configuration?["Encryption:HmacKey"],
          DefaultHmacKey,
          64,
          "Encryption:HmacKey",
          requireConfigured: IsStrictEnvironment(environment)))
  {
  }

  public AesEncryptionService(byte[] aesKey, byte[] hmacKey)
  {
    ArgumentNullException.ThrowIfNull(aesKey);
    ArgumentNullException.ThrowIfNull(hmacKey);

    if (aesKey.Length != 32)
    {
      throw new ArgumentException("AES key must be 32 bytes (256-bit).", nameof(aesKey));
    }

    if (hmacKey.Length == 0)
    {
      throw new ArgumentException("HMAC key cannot be empty.", nameof(hmacKey));
    }

    _aesKey = (byte[])aesKey.Clone();
    _hmacKey = (byte[])hmacKey.Clone();
  }

  public string Encrypt(string plainText)
  {
    if (plainText is null)
    {
      throw new ArgumentNullException(nameof(plainText));
    }

    using var aes = Aes.Create();
    aes.Key = _aesKey;
    aes.Mode = CipherMode.CBC;
    aes.Padding = PaddingMode.PKCS7;
    aes.GenerateIV();

    var iv = aes.IV;
    using var encryptor = aes.CreateEncryptor(aes.Key, iv);
    var plainBytes = Encoding.UTF8.GetBytes(plainText);
    var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

    var combined = new byte[iv.Length + cipherBytes.Length];
    Buffer.BlockCopy(iv, 0, combined, 0, iv.Length);
    Buffer.BlockCopy(cipherBytes, 0, combined, iv.Length, cipherBytes.Length);

    return Convert.ToBase64String(combined);
  }

  public string Decrypt(string cipherText)
  {
    if (cipherText is null)
    {
      throw new ArgumentNullException(nameof(cipherText));
    }

    // Fail loudly on anything that is not our ciphertext format. The only producer of the
    // values this method reads is Encrypt (via the Student phone-number value converter and
    // the seeder, which both write through Encrypt), so an undecryptable value means
    // corruption or a key mismatch, not a legacy plaintext row. Returning the raw input in
    // that case would surface ciphertext (or an attacker-chosen string) as cleartext, so we
    // throw instead. There is no legitimate plaintext-passthrough migration path in this
    // codebase; if one is ever introduced it should migrate rows explicitly, not rely on a
    // silent fallback here.
    byte[] combined;
    try
    {
      combined = Convert.FromBase64String(cipherText);
    }
    catch (FormatException ex)
    {
      throw new InvalidOperationException(
        "Value could not be decrypted: input is not valid base64 ciphertext.", ex);
    }

    if (combined.Length < 16)
    {
      throw new InvalidOperationException(
        "Value could not be decrypted: ciphertext is too short to contain the 16-byte IV.");
    }

    var iv = new byte[16];
    Buffer.BlockCopy(combined, 0, iv, 0, 16);

    var cipherBytesLength = combined.Length - 16;
    var cipherBytes = new byte[cipherBytesLength];
    Buffer.BlockCopy(combined, 16, cipherBytes, 0, cipherBytesLength);

    using var aes = Aes.Create();
    aes.Key = _aesKey;
    aes.Mode = CipherMode.CBC;
    aes.Padding = PaddingMode.PKCS7;
    aes.IV = iv;

    using var decryptor = aes.CreateDecryptor(aes.Key, iv);
    try
    {
      var plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
      return Encoding.UTF8.GetString(plainBytes);
    }
    catch (CryptographicException ex)
    {
      throw new InvalidOperationException(
        "Value could not be decrypted: decryption failed, likely due to a wrong key or corrupted ciphertext.", ex);
    }
  }

  public string ComputePhoneHash(string phoneNumber)
  {
    if (phoneNumber is null)
    {
      throw new ArgumentNullException(nameof(phoneNumber));
    }

    using var hmac = new HMACSHA256(_hmacKey);
    var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(phoneNumber));
    return Convert.ToHexString(hashBytes).ToLowerInvariant();
  }

  private static bool IsStrictEnvironment(IHostEnvironment? environment) =>
    environment is not null
    && !environment.IsDevelopment()
    && !environment.IsEnvironment("Testing");

  private static byte[] ResolveKey(string? value, byte[] fallback, int expectedLength, string keyName, bool requireConfigured)
  {
    if (string.IsNullOrWhiteSpace(value))
    {
      if (requireConfigured)
      {
        throw new InvalidOperationException($"Encryption key '{keyName}' must be configured in non-development environments.");
      }

      return fallback;
    }

    try
    {
      var key = Convert.FromHexString(value);
      if (key.Length == expectedLength)
      {
        return key;
      }
    }
    catch
    {
      // ignored
    }

    try
    {
      var key = Convert.FromBase64String(value);
      if (key.Length == expectedLength)
      {
        return key;
      }
    }
    catch
    {
      // ignored
    }

    throw new InvalidOperationException($"Encryption key '{keyName}' is invalid; expected {expectedLength} bytes in hex or base64 format.");
  }
}
