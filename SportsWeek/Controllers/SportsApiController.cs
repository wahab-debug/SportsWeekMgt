using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Web.Http;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    /// <summary>
    /// Base of every API controller. Login is required everywhere by default (see WebApiConfig);
    /// public pages use [AllowAnonymous] and staff actions use [Authorize(Roles = ...)].
    /// </summary>
    public abstract class SportsApiController : ApiController
    {
        protected const string AdminOnly = "Admin";
        protected const string Staff = "Admin,Mod";

        protected readonly SportsWeekdbEntities db = SportsWeekdbEntities.Create();

        protected int CurrentUserId
        {
            get
            {
                var identity = User == null ? null : User.Identity as ClaimsIdentity;
                var claim = identity == null ? null : identity.FindFirst(ClaimTypes.NameIdentifier);
                return claim == null ? 0 : int.Parse(claim.Value);
            }
        }

        protected string CurrentRegNo
        {
            get { return User.Identity.Name; }
        }

        protected bool IsAdmin
        {
            get { return User.IsInRole("Admin"); }
        }

        protected bool IsStaff
        {
            get { return IsAdmin || User.IsInRole("Mod"); }
        }

        /// <summary>The newest session. Every screen must use this one so they all agree.</summary>
        protected Session CurrentSession()
        {
            return db.Sessions.OrderByDescending(s => s.start_date).ThenByDescending(s => s.id).FirstOrDefault();
        }

        /// <summary>The sport the logged-in event manager runs in the current session, or null.</summary>
        protected SessionSport ManagedSport()
        {
            var session = CurrentSession();
            if (session == null) return null;
            var userId = CurrentUserId;
            return db.SessionSports.FirstOrDefault(s => s.session_id == session.id && s.managed_by == userId);
        }

        /// <summary>Admins manage everything; event managers only the sport assigned to them.</summary>
        protected bool CanManage(int? sessionSportId)
        {
            if (IsAdmin) return true;
            var userId = CurrentUserId;
            return User.IsInRole("Mod") && sessionSportId != null &&
                   db.SessionSports.Any(s => s.id == sessionSportId && s.managed_by == userId);
        }

        protected bool CanManageTeam(Team team)
        {
            if (IsAdmin) return true;
            var userId = CurrentUserId;
            return User.IsInRole("Mod") && db.SessionSports.Any(s =>
                s.session_id == team.session_id && s.sports_id == team.sport_id && s.managed_by == userId);
        }

        /// <summary>
        /// Loads a match for scoring. Returns an error response when it does not exist, belongs to
        /// another manager, has no teams yet, is already over or was not started; otherwise null.
        /// </summary>
        protected HttpResponseMessage LoadOpenMatch(int fixtureId, out Fixture fixture, bool mustBeStarted = true)
        {
            fixture = db.Fixtures.FirstOrDefault(f => f.id == fixtureId);
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Match not found.");
            if (!CanManage(fixture.sessionSport_id)) return Fail(HttpStatusCode.Forbidden, "You do not manage this match.");
            if (fixture.team1_id == null || fixture.team2_id == null)
                return Fail(HttpStatusCode.Conflict, "Both teams must be decided before the match can be played.");
            if (MatchResult.HasEnded(fixture.winner_id))
                return Fail(HttpStatusCode.Conflict, "This match has already ended.");
            if (mustBeStarted && fixture.winner_id == null)
                return Fail(HttpStatusCode.Conflict, "Start the match before adding scores.");
            return null;
        }

        /// <summary>True when every given player is in one of the two teams of the match.</summary>
        protected bool ArePlayersInMatch(Fixture fixture, params int?[] playerIds)
        {
            var ids = playerIds.Where(p => p != null).Select(p => p.Value).Distinct().ToList();
            return db.Players.Count(p => ids.Contains(p.id) &&
                (p.team_id == fixture.team1_id || p.team_id == fixture.team2_id)) == ids.Count;
        }

        /// <summary>One page of a list with the number of all rows. The query must be ordered.</summary>
        protected static object Page<T>(IQueryable<T> query, int page, int pageSize, int maxPageSize = 100)
        {
            pageSize = Math.Max(1, Math.Min(pageSize, maxPageSize));
            page = Math.Max(1, Math.Min(page, 1000000));
            return new { total = query.Count(), items = query.Skip((page - 1) * pageSize).Take(pageSize).ToList() };
        }

        protected HttpResponseMessage Success(object data)
        {
            return Request.CreateResponse(HttpStatusCode.OK, data);
        }

        protected HttpResponseMessage Fail(HttpStatusCode status, string message)
        {
            return Request.CreateResponse(status, new { Message = message });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
