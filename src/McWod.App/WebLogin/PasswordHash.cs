using System.Security.Cryptography;
using System.Text;

namespace McWod.App.WebLogin;

/// <summary>
/// Holds a PBKDF2-SHA256 hash and salt, with the iterations stored so they can go up later.
/// </summary>
public sealed class PasswordHash
{
    // OWASP 2023 value for PBKDF2-SHA256
    private const int DefaultIterations = 600_000;

    /// <summary>
    /// Gets or sets the random salt, base64 encoded.
    /// </summary>
    public string Salt { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the derived key, base64 encoded.
    /// </summary>
    public string Hash { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the number of PBKDF2 rounds.
    /// </summary>
    public int Iterations { get; set; }

    /// <summary>
    /// Creates a new hash of a password with a fresh salt.
    /// </summary>
    /// <param name="password">The plain password.</param>
    /// <returns>
    /// The hash to store.
    /// </returns>
    public static PasswordHash Create(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return new PasswordHash
        {
            Salt = Convert.ToBase64String(salt),
            Hash = Convert.ToBase64String(Derive(password, salt, DefaultIterations)),
            Iterations = DefaultIterations,
        };
    }

    /// <summary>
    /// Returns whether the password matches this hash, compared in constant time.
    /// </summary>
    /// <param name="password">The plain password.</param>
    /// <returns>
    /// True when the password is the same; otherwise, false.
    /// </returns>
    public bool Matches(string password) =>
        CryptographicOperations.FixedTimeEquals(Derive(password, Convert.FromBase64String(Salt), Iterations), Convert.FromBase64String(Hash));

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, 32);
}
