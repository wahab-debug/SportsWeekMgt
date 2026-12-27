using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// Limits how many requests one address can send. Logins and registrations have a lower limit,
    /// because checking a password is expensive.
    /// </summary>
    public class RateLimitHandler : DelegatingHandler
    {
        private readonly RateLimiter all = new RateLimiter(AppConfig.GetInt("RequestsPerMinute", 600));
        private readonly RateLimiter accounts = new RateLimiter(AppConfig.GetInt("LoginsPerMinute", 30));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = HttpContext.Current == null ? "" : HttpContext.Current.Request.UserHostAddress ?? "";
            var path = request.RequestUri.AbsolutePath;
            var isAccount = path.EndsWith("/user/login", StringComparison.OrdinalIgnoreCase) ||
                            path.EndsWith("/user/postuser", StringComparison.OrdinalIgnoreCase);
            var now = DateTime.UtcNow;
            if (all.Allow(address, now) && (!isAccount || accounts.Allow(address, now)))
            {
                return base.SendAsync(request, cancellationToken);
            }
            var response = request.CreateResponse((HttpStatusCode)429, new { Message = "Too many requests. Please wait a minute and try again." });
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(60 - now.Second));
            return Task.FromResult(response);
        }
    }
}
