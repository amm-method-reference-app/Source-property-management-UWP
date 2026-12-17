using System;
using System.Security.Cryptography;

namespace PropertyInsurance.Core.Security
{
    /// <summary>
    /// PBKDF2 password storage with a per-user random salt.
    /// Format: PBKDF2-SHA1$iterations$saltBase64$hashBase64
    /// Deviation: SHA-1 PBKDF2 is used because the UWP-era Rfc2898DeriveBytes(string, byte[], int)
    /// overload does not take a HashAlgorithmName. Documented in docs/STATUS.md.
    /// </summary>
    public static class PasswordHasher
    {
        public const int Iterations = 100000;
        private const int SaltBytes = 16;
        private const int KeyBytes = 32;

        public static string Hash(string password)
        {
            byte[] salt = new byte[SaltBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }
            return HashWithSalt(password, salt, Iterations);
        }

        public static string HashWithSalt(string password, byte[] salt, int iterations)
        {
            if (string.IsNullOrEmpty(password)) throw new ArgumentException("Password is required.");
            using (var kdf = new Rfc2898DeriveBytes(password, salt, iterations))
            {
                byte[] key = kdf.GetBytes(KeyBytes);
                return "PBKDF2-SHA1$" + iterations.ToString() + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(key);
            }
        }

        public static bool Verify(string password, string stored)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(stored)) return false;
            string[] parts = stored.Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2-SHA1") return false;

            int iterations;
            if (!int.TryParse(parts[1], out iterations) || iterations < 1000) return false;

            byte[] salt;
            byte[] expected;
            try
            {
                salt = Convert.FromBase64String(parts[2]);
                expected = Convert.FromBase64String(parts[3]);
            }
            catch (FormatException)
            {
                return false;
            }

            using (var kdf = new Rfc2898DeriveBytes(password, salt, iterations))
            {
                byte[] actual = kdf.GetBytes(expected.Length);
                return FixedTimeEquals(actual, expected);
            }
        }

        /// <summary>Compares without early exit so timing does not reveal the matching prefix length.</summary>
        public static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}
