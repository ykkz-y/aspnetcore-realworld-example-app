using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Conduit.Infrastructure.Security;

// stored format: 1 byte version + PBKDF2-HMAC-SHA512 output.
// hashes created before versioning are 64 bytes of HMAC-SHA512 and are only verified
public class PasswordHasher : IPasswordHasher
{
    private const byte Version = 1;

    // OWASP recommendation for PBKDF2-HMAC-SHA512
    private const int Iterations = 210_000;

    private const int KeyLength = 64;

    private const int LegacyLength = 64;

    public Task<byte[]> Hash(string password, byte[] salt)
    {
        var key = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA512,
            KeyLength
        );

        return Task.FromResult<byte[]>([Version, .. key]);
    }

    public async Task<bool> Verify(string password, byte[] salt, byte[] hash)
    {
        var actual = NeedsRehash(hash) ? LegacyHash(password, salt) : await Hash(password, salt);

        return CryptographicOperations.FixedTimeEquals(actual, hash);
    }

    public bool NeedsRehash(byte[] hash) => hash.Length == LegacyLength;

    private static byte[] LegacyHash(string password, byte[] salt) =>
        HMACSHA512.HashData("realworld"u8, [.. Encoding.UTF8.GetBytes(password), .. salt]);
}
