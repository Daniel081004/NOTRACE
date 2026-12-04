using System;
using System.Security.Cryptography;
using System.Text;

namespace NØTRACE.Helpers;

public static class CryptoHelper
{
    public static string Encrypt(string text, string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] nonce = RandomNumberGenerator.GetBytes(12);

        byte[] key = Rfc2898DeriveBytes.Pbkdf2(
            password, salt, 100_000,
            HashAlgorithmName.SHA256, 32
        );

        byte[] plain = Encoding.UTF8.GetBytes(text);
        byte[] cipher = new byte[plain.Length];
        byte[] tag = new byte[16];

        using (var aes = new AesGcm(key, 16))
            aes.Encrypt(nonce, plain, cipher, tag);

        byte[] result = new byte[44 + cipher.Length];

        Buffer.BlockCopy(salt, 0, result, 0, 16);
        Buffer.BlockCopy(nonce, 0, result, 16, 12);
        Buffer.BlockCopy(tag, 0, result, 28, 16);
        Buffer.BlockCopy(cipher, 0, result, 44, cipher.Length);

        CryptographicOperations.ZeroMemory(key);

        return Convert.ToBase64String(result);
    }

    public static string Decrypt(string encrypted, string password)
    {
        byte[] data = Convert.FromBase64String(encrypted);

        byte[] salt = data[..16];
        byte[] nonce = data[16..28];
        byte[] tag = data[28..44];
        byte[] cipher = data[44..];

        byte[] key = Rfc2898DeriveBytes.Pbkdf2(
            password, salt, 100_000,
            HashAlgorithmName.SHA256, 32
        );

        byte[] plain = new byte[cipher.Length];

        try
        {
            using (var aes = new AesGcm(key, 16))
                aes.Decrypt(nonce, cipher, tag, plain);

            return Encoding.UTF8.GetString(plain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
