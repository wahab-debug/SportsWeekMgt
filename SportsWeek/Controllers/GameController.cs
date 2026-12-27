using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class GameController : SportsApiController
    {
        private static readonly string[] ScoringTypes = { "Cricket", "goalbase", "pointbase", "turnbase" };

        //view all games of current session that is being played
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage gameBySession()
        {
            var session = CurrentSession();
            return gamesBySessionID(session == null ? 0 : session.id);
        }

        //get all games of whole application
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage getAllgames()
        {
            return Success(db.Sports.Select(s => new { s.game, s.id }).ToList());
        }

        //add games in whole application
        [HttpPost, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage addGame(Sport game)
        {
            if (game == null || string.IsNullOrWhiteSpace(game.game) || game.game.Length > 30)
            {
                return Fail(HttpStatusCode.BadRequest, "Game name is required (30 characters at most).");
            }
            if (!ScoringTypes.Contains(game.scoring_type))
            {
                return Fail(HttpStatusCode.BadRequest, "Select a valid scoring type.");
            }
            var name = game.game.Trim();
            if (db.Sports.Any(s => s.game == name))
            {
                return Fail(HttpStatusCode.Conflict, "This game already exists.");
            }
            db.Sports.Add(new Sport { game = name, game_type = game.game_type, scoring_type = game.scoring_type });
            db.SaveChanges();
            return Success("Game list is added");
        }

        //add game in current session to play in current session
        [HttpPost, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage gameAddToLatestSession(SessionSport game)
        {
            if (game == null) return Fail(HttpStatusCode.BadRequest, "Sport and manager are required.");
            var session = CurrentSession();
            if (session == null) return Fail(HttpStatusCode.NotFound, "No session found");
            if (!db.Sports.Any(s => s.id == game.sports_id)) return Fail(HttpStatusCode.BadRequest, "Sport not found.");
            if (!db.Users.Any(u => u.id == game.managed_by && u.role == "Mod"))
            {
                return Fail(HttpStatusCode.BadRequest, "Select a user with the event manager role.");
            }
            if (game.no_of_teams == null || game.no_of_teams < 2)
            {
                return Fail(HttpStatusCode.BadRequest, "Select how many teams are allowed.");
            }
            if (db.SessionSports.Any(s => s.session_id == session.id && s.sports_id == game.sports_id))
            {
                return Fail(HttpStatusCode.Conflict, "This sport is already offered in the current session.");
            }
            if (db.SessionSports.Any(s => s.session_id == session.id && s.managed_by == game.managed_by))
            {
                return Fail(HttpStatusCode.Conflict, "This manager already runs another sport in the current session.");
            }

            db.SessionSports.Add(new SessionSport
            {
                session_id = session.id,
                sports_id = game.sports_id,
                managed_by = game.managed_by,
                no_of_teams = game.no_of_teams
            });
            db.SaveChanges();
            return Success("Game list is added");
        }

        //return type of sport for loading screen of scoring and scoreboard
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage getSportType(int matchid)
        {
            var type = db.Fixtures.Where(f => f.id == matchid).Select(f => f.SessionSport.Sport.scoring_type).FirstOrDefault();
            return type == null ? Fail(HttpStatusCode.NotFound, "Match not found.") : Success(type);
        }

        //take sessionid and return sports offered in that session
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage gamesBySessionID(int sessionId)
        {
            return Success(db.SessionSports.Where(s => s.session_id == sessionId).Select(s => new
            {
                id = s.Sport.id,
                game = s.Sport.game,
                game_type = s.Sport.game_type,
                scoring_type = s.Sport.scoring_type,
                name = s.Session.name,
                start_date = s.Session.start_date,
                end_date = s.Session.end_date,
                sessionsportid = s.id
            }).ToList());
        }
    }
}
