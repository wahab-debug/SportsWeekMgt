using System;
using System.Security.Cryptography;
using System.Text;

namespace SportsWeek.Infrastructure
{
    /// <summary>Salted PBKDF2 hashes, stored as "PBKDF2$iterations$salt$hash" (fits the varchar(100) column).</summary>
    public static class PasswordHasher
    {
        private const string Prefix = "PBKDF2$";
        private const int Iterations = 210000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        public static bool IsHashed(string stored)
        {
            return stored != null && stored.StartsWith(Prefix, StringComparison.Ordinal);
        }

        public static string Hash(string password)
        {
            var salt = new byte[SaltSize];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }
            return Prefix + Iterations + "$" + Convert.ToBase64String(salt) + "$" +
                   Convert.ToBase64String(Derive(password, salt, Iterations));
        }

        /// <summary>Also accepts the old plain-text values so existing users can still log in once.</summary>
        public static bool Verify(string password, string stored)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(stored))
            {
                return false;
            }
            if (!IsHashed(stored))
            {
                return SameBytes(Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(stored));
            }

            var parts = stored.Split('$');
            int iterations;
            if (parts.Length != 4 || !int.TryParse(parts[1], out iterations))
            {
                return false;
            }
            return SameBytes(Derive(password, Convert.FromBase64String(parts[2]), iterations),
                             Convert.FromBase64String(parts[3]));
        }

        private static byte[] Derive(string password, byte[] salt, int iterations)
        {
            using (var kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                return kdf.GetBytes(HashSize);
            }
        }

        /// <summary>Constant-time comparison.</summary>
        public static bool SameBytes(byte[] a, byte[] b)
        {
            var diff = a.Length ^ b.Length;
            for (var i = 0; i < a.Length && i < b.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}
