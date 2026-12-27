using System;
using System.Text;
using SportsWeek.Infrastructure;
using Xunit;

namespace SportsWeek.Tests
{
    public class SecurityTests
    {
        private static readonly byte[] Png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

        [Fact]
        public void Password_hash_verifies_and_fits_the_column()
        {
            var hash = PasswordHasher.Hash("secret-password");
            Assert.True(hash.Length <= 100);
            Assert.DoesNotContain("secret", hash);
            Assert.NotEqual(hash, PasswordHasher.Hash("secret-password"));
            Assert.True(PasswordHasher.Verify("secret-password", hash));
            Assert.False(PasswordHasher.Verify("Secret-password", hash));
        }

        [Fact]
        public void Old_plain_text_passwords_still_verify()
        {
            Assert.True(PasswordHasher.Verify("12345", "12345"));
            Assert.False(PasswordHasher.Verify("1234", "12345"));
            Assert.False(PasswordHasher.Verify("", ""));
        }

        [Fact]
        public void Token_is_rejected_when_changed_or_expired()
        {
            var token = TokenService.Create(42);
            Assert.Equal(42, TokenService.Validate(token));

            var parts = token.Split('.');
            var otherBody = TokenService.Create(1).Split('.')[1];
            Assert.Null(TokenService.Validate(parts[0] + "." + otherBody + "." + parts[2]));
            Assert.Null(TokenService.Validate(TokenService.Create(42, DateTime.UtcNow.AddMinutes(-1))));
            Assert.Null(TokenService.Validate("not.a.token"));
            Assert.Null(TokenService.Validate(null));
        }

        [Fact]
        public void Only_real_images_are_accepted()
        {
            Assert.NotNull(ImageStore.DecodeDataUri("data:image/png;base64," + Convert.ToBase64String(Png)));
            // The type in the data URI is not trusted: the content decides.
            Assert.Equal(".png", ImageStore.DetectExtension(Png));
            var script = Convert.ToBase64String(Encoding.UTF8.GetBytes("<%@ Page Language=\"C#\" %>"));
            Assert.Null(ImageStore.DecodeDataUri("data:image/aspx;base64," + script));
            Assert.Null(ImageStore.DecodeDataUri("data:image/png;base64," + script));
            Assert.Null(ImageStore.DecodeDataUri("data:image/png;base64," + Convert.ToBase64String(Png), maxBytes: 10));
            Assert.Null(ImageStore.DecodeDataUri("https://example.com/a.png"));
        }

        [Fact]
        public void Login_is_blocked_after_five_failures()
        {
            for (var i = 0; i < 4; i++) LoginThrottle.Failed("user|address");
            Assert.False(LoginThrottle.IsBlocked("user|address"));
            LoginThrottle.Failed("user|address");
            Assert.True(LoginThrottle.IsBlocked("user|address"));
            Assert.False(LoginThrottle.IsBlocked("user|other"));
            LoginThrottle.Succeeded("user|address");
            Assert.False(LoginThrottle.IsBlocked("user|address"));
        }

        [Fact]
        public void Requests_are_limited_per_address_and_minute()
        {
            var limiter = new RateLimiter(2);
            var now = new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);
            Assert.True(limiter.Allow("a", now));
            Assert.True(limiter.Allow("a", now.AddSeconds(30)));
            Assert.False(limiter.Allow("a", now.AddSeconds(59)));
            Assert.True(limiter.Allow("b", now.AddSeconds(59)));
            Assert.True(limiter.Allow("a", now.AddSeconds(60)));
        }

        [Fact]
        public void Backup_values_are_written_as_safe_sql()
        {
            Assert.Equal("NULL", SqlScript.Literal(DBNull.Value));
            Assert.Equal("1", SqlScript.Literal(true));
            Assert.Equal("1.5", SqlScript.Literal(1.5));
            Assert.Equal("0x01FF", SqlScript.Literal(new byte[] { 1, 255 }));
            Assert.Equal("'2027-01-02T03:04:05.006'", SqlScript.Literal(new DateTime(2027, 1, 2, 3, 4, 5, 6)));
            Assert.Equal("N'O''Neill'", SqlScript.Literal("O'Neill"));
            // A line with only GO would split the script in two.
            Assert.DoesNotContain("\n", SqlScript.Literal("a\nGO\nb"));
            Assert.DoesNotContain("$(", SqlScript.Literal("$(x)"));
            Assert.Equal("[a]]b]", SqlScript.Name("a]b"));
        }
    }
}
