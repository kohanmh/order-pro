namespace OrderPro.Modules.Identity.Application.Abstractions.Security;

public interface IEncryptionService
{
    string Encrypt(string plainText);
    string Decrypt(string cipherText);
}