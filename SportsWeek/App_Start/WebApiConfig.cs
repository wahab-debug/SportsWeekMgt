using System.Web.Http;
using System.Web.Http.Cors;
using System.Web.Http.ExceptionHandling;
using SportsWeek.Infrastructure;

namespace SportsWeek
{
    public static class WebApiConfig
    {
        public static void Register(HttpConfiguration config)
        {
            // Only our own website may call the API from a browser (AllowedOrigins setting).
            config.EnableCors(new EnableCorsAttribute(AppConfig.AllowedOrigins, headers: "*", methods: "*") { SupportsCredentials = true });

            // Error details go to the server log, never to the caller.
            config.IncludeErrorDetailPolicy = IncludeErrorDetailPolicy.Never;
            config.MessageHandlers.Add(new RequestLogHandler());
            config.Services.Add(typeof(IExceptionLogger), new ControllerErrorLogger());
            config.Services.Replace(typeof(IExceptionHandler), new ControllerErrorHandler());

            config.MessageHandlers.Add(new RateLimitHandler());
            config.MessageHandlers.Add(new GzipHandler());
            config.MessageHandlers.Add(new CacheClearHandler());

            // Login is required unless an action says [AllowAnonymous].
            config.MessageHandlers.Add(new TokenAuthenticationHandler());
            config.Filters.Add(new AuthorizeAttribute());

            config.MapHttpAttributeRoutes();
            config.Routes.MapHttpRoute(
                name: "DefaultApi",
                routeTemplate: "api/{controller}/{action}/{id}",
                defaults: new { id = RouteParameter.Optional }
            );
        }
    }
}
