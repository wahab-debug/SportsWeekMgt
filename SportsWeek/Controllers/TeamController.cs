using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.DTOs;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class TeamController : SportsApiController
    {
        // Logos are stored inside the Teams table, so they are kept smaller than match photos.
        private const int MaxLogoBytes = 2 * 1024 * 1024;

        private static bool IsValidLogo(string dataUri)
        {
            return string.IsNullOrEmpty(dataUri) || ImageStore.DecodeDataUri(dataUri, MaxLogoBytes) != null;
        }

        /* get all teams of latest session which are approved*/
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage getTeams()
        {
            var session = CurrentSession();
            var sessionId = session == null ? 0 : session.id;
            return Success(db.Teams.Where(t => t.session_id == sessionId && t.teamStatus == 1)
                .Select(t => new { t.Tname, t.image_path, t.teamid, t.className }).ToList());
        }

        //get a specific team details based on its team id
        [HttpGet]
        public HttpResponseMessage getByTeamId(int teamid)
        {
            return Success(db.Teams.Where(t => t.teamid == teamid)
                .Select(t => new
                {
                    t.Tname, t.image_path, t.teamid, t.className, t.session_id, t.captain_id, t.sport_id, t.teamStatus
                }).ToList());
        }

        //apply with a team for the current session; the logged-in user becomes its captain
        //the front end shows a message for each errorcode
        [HttpPost]
        public HttpResponseMessage postTeam(TeamDTOs input)
        {
            Func<HttpStatusCode, int, HttpResponseMessage> refuse =
                (status, code) => Request.CreateResponse(status, new { errorcode = code });

            var session = CurrentSession();
            if (session == null || session.start_date < DateTime.Now)
            {
                return refuse(HttpStatusCode.NotFound, 1); // enrolment closes when the session starts
            }
            var name = input == null ? "" : (input.Tname ?? "").Trim();
            var className = input == null ? "" : (input.className ?? "").Trim();
            if (name.Length == 0 || name.Length > 50 || className.Length > 20 || !IsValidLogo(input.Image_path))
            {
                return Fail(HttpStatusCode.BadRequest, "Enter a team name (50 characters at most) and a JPG, PNG, GIF or WebP logo of 2 MB at most.");
            }
            if (db.Teams.Any(t => t.Tname == name && t.session_id == session.id))
            {
                return refuse(HttpStatusCode.Conflict, 3); // name already used in this session
            }
            var regNo = CurrentRegNo;
            var student = db.Students.FirstOrDefault(s => s.reg_no == regNo);
            if (student == null)
            {
                return refuse(HttpStatusCode.NotFound, 6); // the user is not a known student
            }
            var sport = db.SessionSports.FirstOrDefault(s => s.sports_id == input.sport_id && s.session_id == session.id);
            if (sport == null)
            {
                return refuse(HttpStatusCode.NotFound, 7); // sport not offered in this session
            }
            var userId = CurrentUserId;
            if (db.Teams.Any(t => t.captain_id == userId && t.session_id == session.id && t.sport_id == input.sport_id))
            {
                return refuse(HttpStatusCode.Conflict, 4); // already captain of a team in this sport
            }
            if (db.Teams.Count(t => t.session_id == session.id && t.sport_id == input.sport_id) >= sport.no_of_teams)
            {
                return refuse(HttpStatusCode.Conflict, 10); // all places are taken
            }
            var isSingle = input.TeamType == "SingleUser";
            if (isSingle && IsAlreadyPlaying(student.reg_no, input.sport_id, session.id))
            {
                return Fail(HttpStatusCode.Conflict, "You already play in another team of this sport.");
            }

            var team = new Team
            {
                Tname = name,
                className = className,
                captain_id = userId,
                session_id = session.id,
                sport_id = input.sport_id,
                image_path = input.Image_path,
                teamStatus = 0, // always waits for approval
                teamGender = student.gender
            };
            if (isSingle)
            {
                team.Players.Add(new Player { reg_no = student.reg_no });
            }
            db.Teams.Add(team);
            db.SaveChanges();
            return Success(new { team.teamid });
        }

        private bool IsAlreadyPlaying(string regNo, int sportId, int sessionId)
        {
            return db.Players.Any(p => p.reg_no == regNo && p.Team.sport_id == sportId && p.Team.session_id == sessionId);
        }

        //update team name, class name and image; only managers can change the status
        [HttpPost]
        public HttpResponseMessage updateTeam(int id, Team input)
        {
            var team = db.Teams.FirstOrDefault(t => t.teamid == id);
            if (team == null) return Fail(HttpStatusCode.NotFound, "Team not found.");
            var isManager = CanManageTeam(team);
            if (!isManager && team.captain_id != CurrentUserId) return Fail(HttpStatusCode.Forbidden, "You can only change your own team.");

            var name = input == null ? "" : (input.Tname ?? "").Trim();
            if (name.Length == 0 || name.Length > 50 || (input.className ?? "").Length > 20)
            {
                return Fail(HttpStatusCode.BadRequest, "Enter a team name (50 characters at most).");
            }
            if (input.image_path != team.image_path && !IsValidLogo(input.image_path))
            {
                return Fail(HttpStatusCode.BadRequest, "Choose a JPG, PNG, GIF or WebP logo of 2 MB at most.");
            }
            if (db.Teams.Any(t => t.Tname == name && t.session_id == team.session_id && t.teamid != id))
            {
                return Fail(HttpStatusCode.Conflict, "Another team already has this name.");
            }

            team.Tname = name;
            team.className = (input.className ?? "").Trim();
            team.image_path = input.image_path;
            if (isManager && input.teamStatus <= 1) team.teamStatus = input.teamStatus;
            db.SaveChanges();
            return Success("updated");
        }

        //teams of the sport run by the logged-in event manager in the current session
        [HttpGet, Authorize(Roles = Staff)]
        public HttpResponseMessage AllTeamsByEM()
        {
            var managed = ManagedSport();
            if (managed == null) return Fail(HttpStatusCode.NotFound, "No sport assigned yet");
            return Success(db.Teams
                .Where(t => t.session_id == managed.session_id && t.sport_id == managed.sports_id)
                .Select(t => new
                {
                    t.Tname,
                    captainRegNo = t.User.registration_no,
                    t.image_path,
                    status = t.teamStatus,
                    t.teamid,
                    t.className
                }).ToList());
        }

        //approve a team; its captain gets the captain role unless they already have a higher one
        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage ApproveTeamById([FromBody] int teamid)
        {
            var team = db.Teams.FirstOrDefault(t => t.teamid == teamid);
            if (team == null) return Fail(HttpStatusCode.NotFound, "Team not found.");
            if (!CanManageTeam(team)) return Fail(HttpStatusCode.Forbidden, "You do not manage this sport.");

            if (team.User != null && team.User.role == "User") team.User.role = "Captain";
            team.teamStatus = 1;
            db.SaveChanges();
            return Success("Team approved successfully.");
        }

        //number of teams allowed in the sport run by the logged-in event manager
        [HttpGet, Authorize(Roles = Staff)]
        public HttpResponseMessage allowedTeams()
        {
            var managed = ManagedSport();
            return managed == null
                ? Fail(HttpStatusCode.NotFound, "No sport assigned yet")
                : Success(managed.no_of_teams);
        }

        //gets name and id of teams that are playing match for a fixture id
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage playingTeams(int fixtureId)
        {
            var fixture = db.Fixtures.FirstOrDefault(f => f.id == fixtureId);
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Match not found.");
            return Success(new
            {
                Team1 = fixture.Team == null ? "Team undecided" : fixture.Team.Tname,
                Team2 = fixture.Team1 == null ? "Team undecided" : fixture.Team1.Tname,
                team1Id = fixture.team1_id,
                team2Id = fixture.team2_id
            });
        }

        //teams the logged-in user applied with, newest first
        [HttpGet]
        public HttpResponseMessage getUserAppliedTeams()
        {
            var userId = CurrentUserId;
            return Success(db.Teams.Where(t => t.captain_id == userId).OrderByDescending(t => t.teamid)
                .Select(t => new { t.teamid, t.Tname, t.teamStatus, t.image_path, t.className, sport = t.Sport.game }).ToList());
        }

        //ids of the teams that won a match in the sport run by the logged-in event manager
        [HttpGet, Authorize(Roles = Staff)]
        public HttpResponseMessage AllWinnerTeamsByEM()
        {
            var managed = ManagedSport();
            if (managed == null) return Fail(HttpStatusCode.NotFound, "No sport assigned yet");
            return Success(db.Fixtures.Where(f => f.sessionSport_id == managed.id && f.winner_id > 0)
                .Select(f => f.winner_id).ToList());
        }
    }
}
