using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace SportsWeek.Infrastructure
{
    /// <summary>Compresses the JSON answers of the API with gzip.</summary>
    public class GzipHandler : DelegatingHandler
    {
        private const int WorthCompressing = 1024;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            var type = response.Content == null || response.Content.Headers.ContentType == null
                ? null : response.Content.Headers.ContentType.MediaType;
            if (type != "application/json" || response.Content.Headers.ContentEncoding.Any() ||
                !request.Headers.AcceptEncoding.Any(e => e.Value == "gzip" && e.Quality != 0)) return response;

            var body = await response.Content.ReadAsByteArrayAsync();
            if (body.Length < WorthCompressing) return response;
            var buffer = new MemoryStream();
            using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, true)) gzip.Write(body, 0, body.Length);
            var compressed = new ByteArrayContent(buffer.ToArray());
            compressed.Headers.ContentType = response.Content.Headers.ContentType;
            compressed.Headers.ContentEncoding.Add("gzip");
            response.Content = compressed;
            response.Headers.Vary.Add("Accept-Encoding");
            return response;
        }
    }

    /// <summary>
    /// Serves the files of the website when it is published in the same folder as the API: the Brotli copy
    /// made by the website build when there is one, and a browser cache time that fits the file.
    /// Never sends the backups, the logs or the program itself.
    /// </summary>
    public class WebsiteFilesModule : IHttpModule
    {
        // Angular puts a hash of the contents in these names, so a file never changes under the same name.
        private static readonly Regex Hashed = new Regex(@"^/(media/)?[\w.-]+-[A-Z0-9]{8}\.(js|css|woff2?)$");
        private static readonly Regex Private = new Regex(@"^/+(App_Data|bin)([/\\]|$)", RegexOptions.IgnoreCase);
        private static readonly Regex Website = new Regex(@"^/((media/)?[\w-]+(\.[\w-]+)*\.(js|css|woff2?)|index\.html)$");

        public void Init(HttpApplication application)
        {
            application.BeginRequest += (sender, e) => Serve(((HttpApplication)sender).Context);
        }

        private static void Serve(HttpContext context)
        {
            var path = context.Request.Path;
            if (Private.IsMatch(path))
            {
                // IIS refuses these folders too, but the backups must not depend on the settings of a host.
                context.Response.StatusCode = 404;
                context.ApplicationInstance.CompleteRequest();
                return;
            }
            if (context.Request.HttpMethod != "GET" || !Website.IsMatch(path)) return;
            var file = context.Server.MapPath("~" + path);
            if (!File.Exists(file)) return;
            Send(context, file, Hashed.IsMatch(path));
            context.ApplicationInstance.CompleteRequest();
        }

        /// <summary>Sends index.html for an address that the website itself handles, such as /login.</summary>
        public static bool SendIndex(HttpContext context)
        {
            var file = context.Server.MapPath("~/index.html");
            if (!File.Exists(file)) return false;
            Send(context, file, false);
            return true;
        }

        private static void Send(HttpContext context, string file, bool neverChanges)
        {
            var response = context.Response;
            response.ContentType = MimeMapping.GetMimeMapping(file);
            response.AppendHeader("Vary", "Accept-Encoding");
            response.CacheControl = neverChanges ? "public" : "no-cache";
            if (neverChanges)
            {
                response.Cache.SetMaxAge(TimeSpan.FromDays(365));
                response.Cache.AppendCacheExtension("immutable");
            }
            var accepted = context.Request.Headers["Accept-Encoding"] ?? "";
            var hasBrotli = accepted.Split(',').Any(e => e.Split(';')[0].Trim().Equals("br", StringComparison.OrdinalIgnoreCase));
            if (hasBrotli && File.Exists(file + ".br"))
            {
                response.AppendHeader("Content-Encoding", "br");
                file += ".br";
            }
            response.TransmitFile(file);
        }

        public void Dispose()
        {
        }
    }
}
