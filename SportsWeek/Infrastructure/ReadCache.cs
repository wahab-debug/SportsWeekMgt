using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Caching;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http.Controllers;
using System.Web.Http.Filters;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// Keeps the answers of public pages in memory. Every change made through the API empties the cache at
    /// once; the time limit is only for changes made directly in the database.
    /// Only for actions that give every visitor the same answer.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public class CachedReadAttribute : ActionFilterAttribute
    {
        private const string EntryKey = "CachedRead";
        private static readonly TimeSpan Limit = TimeSpan.FromMinutes(1);
        private static readonly MemoryCache Cache = new MemoryCache("reads",
            new System.Collections.Specialized.NameValueCollection { { "cacheMemoryLimitMegabytes", "32" }, { "pollingInterval", "00:00:30" } });
        private static long version;

        private class Entry
        {
            public byte[] Body;
            public MediaTypeHeaderValue Type;
        }

        public static void Clear()
        {
            // Old answers have the old version in their key and are never found again.
            Interlocked.Increment(ref version);
        }

        public override void OnActionExecuting(HttpActionContext context)
        {
            // The version from before the database is read: an answer that a change overtakes is not used later.
            var key = Interlocked.Read(ref version) + "|" + context.Request.RequestUri.PathAndQuery;
            var entry = Cache.Get(key) as Entry;
            if (entry == null)
            {
                context.Request.Properties[EntryKey] = key;
                return;
            }
            var response = context.Request.CreateResponse(HttpStatusCode.OK);
            response.Content = new ByteArrayContent(entry.Body);
            response.Content.Headers.ContentType = entry.Type;
            response.Headers.Add("X-Cache", "HIT");
            context.Response = response;
        }

        public override async Task OnActionExecutedAsync(HttpActionExecutedContext context, CancellationToken cancellationToken)
        {
            object key;
            if (context.Response == null || context.Response.StatusCode != HttpStatusCode.OK || context.Response.Content == null ||
                !context.Request.Properties.TryGetValue(EntryKey, out key)) return;
            var entry = new Entry
            {
                Body = await context.Response.Content.ReadAsByteArrayAsync(),
                Type = context.Response.Content.Headers.ContentType
            };
            Cache.Set((string)key, entry, DateTimeOffset.UtcNow.Add(Limit));
        }
    }

    /// <summary>Empties the cache after every successful change.</summary>
    public class CacheClearHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            var isLogin = request.RequestUri.AbsolutePath.EndsWith("/user/login", StringComparison.OrdinalIgnoreCase);
            if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Options && !isLogin) CachedReadAttribute.Clear();
            return response;
        }
    }
}
