using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class SessionController : SportsApiController
    {
        //return all sessions ever played
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage sessionList()
        {
            return Success(db.Sessions.OrderByDescending(s => s.start_date).ThenByDescending(s => s.id)
                .Select(s => new { s.id, s.name, s.start_date, s.end_date }).ToList());
        }

        //return name of current session
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage currentSession()
        {
            var session = CurrentSession();
            return Success(session == null ? null : session.name);
        }

        //add session in app
        [HttpPost, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage sessionAdd(Session session)
        {
            if (session == null || string.IsNullOrWhiteSpace(session.name) || session.name.Length > 50 ||
                session.start_date == null || session.end_date == null)
            {
                return Fail(HttpStatusCode.BadRequest, "Name, start date and end date are required.");
            }
            if (session.end_date < session.start_date)
            {
                return Fail(HttpStatusCode.BadRequest, "The end date cannot be before the start date.");
            }
            var name = session.name.Trim();
            if (db.Sessions.Any(s => s.name == name))
            {
                return Fail(HttpStatusCode.Conflict, "A session with this name already exists.");
            }
            db.Sessions.Add(new Session { name = name, start_date = session.start_date, end_date = session.end_date });
            db.SaveChanges();
            return Success("added");
        }
    }
}
