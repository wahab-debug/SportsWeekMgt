using System;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// Issues and checks HMAC-SHA256 signed JWTs. The token only says who the user is;
    /// the role is read from the database on every request, so role changes apply at once.
    /// </summary>
    public static class TokenService
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly byte[] Key = LoadKey();
        private const string Header = "{\"alg\":\"HS256\",\"typ\":\"JWT\"}";

        private static byte[] LoadKey()
        {
            var secret = AppConfig.JwtSecret;
            if (secret != null)
            {
                if (secret.Length < 32)
                {
                    throw new InvalidOperationException("JwtSecret must be at least 32 characters long.");
                }
                return Encoding.UTF8.GetBytes(secret);
            }

            // Nothing configured: use a random key. Safe, but everyone is logged out when the app restarts.
            System.Diagnostics.Trace.TraceWarning("JwtSecret is not set; using a temporary key.");
            var key = new byte[64];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(key);
            }
            return key;
        }

        public static string Create(int userId)
        {
            return Create(userId, DateTime.UtcNow.Add(Lifetime));
        }

        public static string Create(int userId, DateTime expiresUtc)
        {
            var payload = JsonConvert.SerializeObject(new { sub = userId, exp = (long)(expiresUtc - Epoch).TotalSeconds });
            var body = Encode(Encoding.UTF8.GetBytes(Header)) + "." + Encode(Encoding.UTF8.GetBytes(payload));
            return body + "." + Encode(Sign(body));
        }

        /// <summary>Returns the user id, or null when the token is forged, damaged or expired.</summary>
        public static int? Validate(string token)
        {
            try
            {
                var parts = (token ?? "").Split('.');
                if (parts.Length != 3 ||
                    !PasswordHasher.SameBytes(Sign(parts[0] + "." + parts[1]), Decode(parts[2])))
                {
                    return null;
                }
                var payload = JObject.Parse(Encoding.UTF8.GetString(Decode(parts[1])));
                if (Epoch.AddSeconds((long)payload["exp"]) <= DateTime.UtcNow)
                {
                    return null;
                }
                return (int)payload["sub"];
            }
            catch (Exception ex) when (ex is FormatException || ex is JsonException || ex is ArgumentException)
            {
                return null;
            }
        }

        private static byte[] Sign(string body)
        {
            using (var hmac = new HMACSHA256(Key))
            {
                return hmac.ComputeHash(Encoding.UTF8.GetBytes(body));
            }
        }

        private static string Encode(byte[] data)
        {
            return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static byte[] Decode(string text)
        {
            var s = text.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
        }
    }
}
