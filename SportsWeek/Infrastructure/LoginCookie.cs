using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// Keeps the login token in a cookie that scripts cannot read. It is sent over HTTPS only when the
    /// site is opened with HTTPS, and never with requests started by another website.
    /// </summary>
    public static class LoginCookie
    {
        public const string Name = "sportsweek_login";
        /// <summary>
        /// Every change must carry this header. Another website cannot add it without our permission (CORS),
        /// so it cannot make a visitor's browser change something here.
        /// </summary>
        public const string RequiredHeader = "X-Requested-With";

        public static void Set(HttpResponseMessage response, HttpRequestMessage request, string token)
        {
            Write(response, request, token, (int)TokenService.Lifetime.TotalSeconds);
        }

        public static void Clear(HttpResponseMessage response, HttpRequestMessage request)
        {
            Write(response, request, "", 0);
        }

        private static void Write(HttpResponseMessage response, HttpRequestMessage request, string value, int maxAge)
        {
            var secure = request.RequestUri.Scheme == Uri.UriSchemeHttps ? "; Secure" : "";
            response.Headers.Add("Set-Cookie", Name + "=" + value + "; Max-Age=" + maxAge + "; Path=/; HttpOnly; SameSite=Strict" + secure);
            response.Headers.CacheControl = new CacheControlHeaderValue { NoStore = true };
        }

        /// <summary>The token of this request, or null when there is none that may be trusted.</summary>
        public static string Read(HttpRequestMessage request)
        {
            var cookie = request.Headers.GetCookies(Name).Select(c => c[Name].Value).FirstOrDefault();
            if (string.IsNullOrEmpty(cookie)) return null;
            var changesData = request.Method != HttpMethod.Get && request.Method != HttpMethod.Head;
            return changesData && !request.Headers.Contains(RequiredHeader) ? null : cookie;
        }
    }
}
