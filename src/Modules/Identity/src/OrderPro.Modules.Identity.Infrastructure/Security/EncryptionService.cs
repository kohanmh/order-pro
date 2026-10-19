using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Identity.Application.Abstractions.Security;

namespace OrderPro.Modules.Identity.Infrastructure.Security;

internal sealed class AesEncryptionService(
    IOptions<EncryptionOptions> options) : IEncryptionService
{
    public string Encrypt(string plainText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plainText);

        using var aes = Aes.Create();

        aes.KeySize = 256;
        aes.GenerateIV();

        aes.Key = Convert.FromBase64String(options.Value.Key);

        using ICryptoTransform encryptor = aes.CreateEncryptor();

        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        // IV + CipherText
        byte[] result = new byte[aes.IV.Length + cipherBytes.Length];

        Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);

        Buffer.BlockCopy(cipherBytes, 0, result, aes.IV.Length, cipherBytes.Length);

        return Convert.ToBase64String(result);
    }

    public string Decrypt(string cipherText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cipherText);

        byte[] encryptedBytes = Convert.FromBase64String(cipherText);

        using var aes = Aes.Create();

        aes.KeySize = 256;
        aes.Key = Convert.FromBase64String(options.Value.Key);

        int ivSize = aes.BlockSize / 8;

        byte[] iv = encryptedBytes[..ivSize];
        byte[] cipherBytes = encryptedBytes[ivSize..];

        aes.IV = iv;

        using ICryptoTransform decryptor = aes.CreateDecryptor();

        byte[] plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
