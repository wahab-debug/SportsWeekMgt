using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Formatting;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http.Controllers;
using SportsWeek.Models;

namespace SportsWeek.Infrastructure
{
    /// <summary>Turns "Authorization: Bearer ..." into the logged-in user for this request.</summary>
    public class TokenAuthenticationHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // Ignore any identity supplied by the host: only our own tokens count.
            var context = request.GetRequestContext();
            context.Principal = new ClaimsPrincipal(new ClaimsIdentity());

            var header = request.Headers.Authorization;
            if (header != null && header.Scheme == "Bearer")
            {
                var userId = TokenService.Validate(header.Parameter);
                if (userId != null)
                {
                    using (var db = SportsWeekdbEntities.Create())
                    {
                        var user = db.Users.Where(u => u.id == userId)
                            .Select(u => new { u.id, u.registration_no, u.role }).FirstOrDefault();
                        if (user != null)
                        {
                            var identity = new ClaimsIdentity("Bearer");
                            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.id.ToString()));
                            identity.AddClaim(new Claim(ClaimTypes.Name, user.registration_no ?? ""));
                            identity.AddClaim(new Claim(ClaimTypes.Role, user.role ?? ""));
                            context.Principal = new ClaimsPrincipal(identity);
                        }
                    }
                }
            }
            return base.SendAsync(request, cancellationToken);
        }
    }

    /// <summary>Logs the details of server errors and sends the caller a neutral message instead.</summary>
    public class SafeErrorHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.InternalServerError)
            {
                var detail = response.Content == null ? "" : await response.Content.ReadAsStringAsync();
                Trace.TraceError("{0} {1} failed: {2}", request.Method, request.RequestUri.AbsolutePath, detail);
                // Only the body is replaced: the CORS headers are needed for the browser to show the message.
                response.Content = new ObjectContent<object>(
                    new { Message = "Something went wrong on the server. Please try again." }, new JsonMediaTypeFormatter());
            }
            return response;
        }
    }
}
