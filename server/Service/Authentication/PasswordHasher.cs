using System.Security.Cryptography;

namespace Service.Authentication;

public sealed class PasswordHasher
{
    private const int SaltSize = 16; //recommended number of bits 128 = 16 bytes
    private const int HashSize = 32; //recommended number of bits 256 = 32 bytes
    private const int Iterations = 100000;

    private readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA512; //algorithm for hashing passwords

    public string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algorithm, HashSize); //helps create password hash in a safe way that is resistant to Brute Force attacks

        return $"{Convert.ToHexString(hash)}-{Convert.ToHexString(salt)}";
    }

    public bool Verify(string password, string stored) //used since hashing is one way, this just checks if the password matches the stored hashed password
    {
        var parts = stored.Split('-', 2);
        if (parts.Length != 2)
            return false;
        
        if (parts[0].Length != HashSize * 2 || !parts[0].All(Uri.IsHexDigit))
            return false;

        if (parts[1].Length != SaltSize * 2 || !parts[1].All(Uri.IsHexDigit))
            return false;

        var expectedHash = Convert.FromHexString(parts[0]);
        var salt = Convert.FromHexString(parts[1]);
        var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algorithm, HashSize);
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }
    
}