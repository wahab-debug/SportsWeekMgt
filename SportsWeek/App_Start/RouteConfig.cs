using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace SportsWeek
{
    public class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");

            routes.MapRoute(
                // Addresses without a file extension belong to the website, except those of the API and the uploads.
                name: "Website",
                url: "{*path}",
                defaults: new { controller = "Home", action = "Index", path = "" },
                constraints: new { path = @"^(?!(api|uploads|Resources)(/|$))[^.]*$" }
            );
        }
    }
}
