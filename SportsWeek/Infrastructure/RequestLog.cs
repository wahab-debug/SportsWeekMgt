using System;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Formatting;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http.ExceptionHandling;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// Gives every request a number, measures it and writes it to the log. It is the outermost handler,
    /// so it also sees the requests that the other handlers refuse and the errors inside them.
    /// </summary>
    public class RequestLogHandler : DelegatingHandler
    {
        public const string Header = "X-Request-Id";
        private const string IdKey = "RequestLogId";
        private const int ClientClosedRequest = 499;

        public static string IdOf(HttpRequestMessage request)
        {
            object id;
            return request != null && request.Properties.TryGetValue(IdKey, out id) ? (string)id : null;
        }

        /// <summary>For example "Matches/getMatches". Never the address itself, which can hold a registration number.</summary>
        public static string ActionOf(HttpRequestMessage request)
        {
            var action = request == null ? null : request.GetActionDescriptor();
            return action == null ? "unknown" : action.ControllerDescriptor.ControllerName + "/" + action.ActionName;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var id = Guid.NewGuid().ToString("N").Substring(0, 8);
            request.Properties[IdKey] = id;
            var watch = Stopwatch.StartNew();
            HttpResponseMessage response = null;
            var status = 500;
            try
            {
                try
                {
                    response = await base.SendAsync(request, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    status = ClientClosedRequest;
                    throw;
                }
                catch (Exception ex)
                {
                    // An error in one of the handlers, for example while the login is looked up.
                    Log.Error(ActionOf(request), ex, id);
                    response = ServerError.Response(request, ex);
                }
                status = (int)response.StatusCode;
                response.Headers.Add(Header, id);
                return response;
            }
            finally
            {
                var cached = response != null && response.Headers.Contains("X-Cache");
                Log.Request(id, request.Method.Method, ActionOf(request), status, watch.ElapsedMilliseconds, UserOf(request), cached);
            }
        }

        private static int UserOf(HttpRequestMessage request)
        {
            var user = request.GetRequestContext().Principal as ClaimsPrincipal;
            var claim = user == null ? null : user.FindFirst(ClaimTypes.NameIdentifier);
            int id;
            return claim != null && int.TryParse(claim.Value, out id) ? id : 0;
        }
    }

    /// <summary>Writes the real cause of an error in a controller to the log. The caller only gets its number.</summary>
    public class ControllerErrorLogger : ExceptionLogger
    {
        public override void Log(ExceptionLoggerContext context)
        {
            Infrastructure.Log.Error(RequestLogHandler.ActionOf(context.Request), context.Exception, RequestLogHandler.IdOf(context.Request));
        }
    }

    /// <summary>Turns an error in a controller into a neutral answer.</summary>
    public class ControllerErrorHandler : ExceptionHandler
    {
        public override bool ShouldHandle(ExceptionHandlerContext context)
        {
            return true;
        }

        public override void Handle(ExceptionHandlerContext context)
        {
            context.Result = new System.Web.Http.Results.ResponseMessageResult(ServerError.Response(context.Request, context.Exception));
        }
    }

    public static class ServerError
    {
        public static HttpResponseMessage Response(HttpRequestMessage request, Exception exception)
        {
            var timedOut = IsTimeout(exception);
            var message = timedOut
                ? "The database took too long to answer. Please try again in a moment."
                : "Something went wrong on the server. Please try again.";
            if (timedOut && request.Method != HttpMethod.Get) message += " First check whether your change was saved.";
            return new HttpResponseMessage(timedOut ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.InternalServerError)
            {
                RequestMessage = request,
                Content = new ObjectContent<object>(
                    new { Message = message + " (Error " + RequestLogHandler.IdOf(request) + ")" }, new JsonMediaTypeFormatter())
            };
        }

        private static bool IsTimeout(Exception exception)
        {
            for (var e = exception; e != null; e = e.InnerException)
            {
                var sql = e as SqlException;
                if (sql != null && sql.Number == -2) return true;
            }
            return false;
        }
    }
}
