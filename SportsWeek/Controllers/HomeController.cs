using System.Web.Mvc;
using SportsWeek.Infrastructure;

namespace SportsWeek.Controllers
{
    public class HomeController : Controller
    {
        /// <summary>The website when it is published in the same folder as the API, otherwise a short page.</summary>
        public ActionResult Index(string path = "")
        {
            if (WebsiteFilesModule.SendIndex(System.Web.HttpContext.Current)) return new EmptyResult();
            if (path != "") return HttpNotFound();
            ViewBag.Title = "Home Page";
            return View();
        }
    }
}
