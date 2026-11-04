namespace dotnet_campus_canteen.Infrastructure.Encryption;

public interface IEncryptionService
{
  string Encrypt(string plainText);
  string Decrypt(string cipherText);
  string ComputePhoneHash(string phoneNumber);
}
