using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http.Controllers;
using SportsWeek.Models;

namespace SportsWeek.Infrastructure
{
    /// <summary>Turns the login cookie into the logged-in user for this request.</summary>
    public class TokenAuthenticationHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // Ignore any identity supplied by the host: only our own tokens count.
            var context = request.GetRequestContext();
            context.Principal = new ClaimsPrincipal(new ClaimsIdentity());

            var token = LoginCookie.Read(request);
            if (token != null)
            {
                var userId = TokenService.Validate(token);
                if (userId != null)
                {
                    using (var db = SportsWeekdbEntities.Create())
                    {
                        var user = db.Users.Where(u => u.id == userId)
                            .Select(u => new { u.id, u.registration_no, u.role }).FirstOrDefault();
                        if (user != null)
                        {
                            var identity = new ClaimsIdentity("LoginCookie");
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
}
