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
    }
}
