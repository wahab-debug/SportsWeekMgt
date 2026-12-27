using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class PlayerController : SportsApiController
    {
        private const int MaxPlayers = 12;

        //get list of players of a team
        [HttpGet]
        public HttpResponseMessage getTeamPlayers(int teamId)
        {
            return Success(db.Players.Where(p => p.team_id == teamId)
                .Select(p => new { p.reg_no, teamName = p.Team.Tname, playerName = p.Student.name, playerId = p.id }).ToList());
        }

        //add players to a team; allowed for its captain and for the manager of the sport
        [HttpPost]
        public HttpResponseMessage AddPlayer([FromBody] string[] players, int teamId)
        {
            var team = db.Teams.FirstOrDefault(t => t.teamid == teamId);
            if (team == null) return Fail(HttpStatusCode.NotFound, "Team not found.");
            if (team.captain_id != CurrentUserId && !CanManageTeam(team)) return Fail(HttpStatusCode.Forbidden, "You can only add players to your own team.");

            var regNos = (players ?? new string[0]).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim().ToLower()).Distinct().ToList();
            if (regNos.Count == 0) return Fail(HttpStatusCode.BadRequest, "Select at least one player.");
            var currentCount = db.Players.Count(p => p.team_id == team.teamid);
            if (currentCount + regNos.Count > MaxPlayers)
            {
                return Fail(HttpStatusCode.BadRequest, "A team can have " + MaxPlayers + " players at most. It has " + currentCount + " now.");
            }

            var students = db.Students.Where(s => regNos.Contains(s.reg_no.ToLower())).ToList();
            if (students.Count != regNos.Count) return Fail(HttpStatusCode.BadRequest, "One or more players are not registered students.");
            if (students.Any(s => s.gender != team.teamGender)) return Fail(HttpStatusCode.BadRequest, "All players of a team must have the same gender.");
            var taken = db.Players
                .Where(p => regNos.Contains(p.reg_no.ToLower()) && p.Team.sport_id == team.sport_id && p.Team.session_id == team.session_id)
                .Select(p => p.reg_no).FirstOrDefault();
            if (taken != null) return Fail(HttpStatusCode.Conflict, "Player " + taken + " already plays in a team of this sport.");

            foreach (var student in students)
            {
                db.Players.Add(new Player { reg_no = student.reg_no, team_id = team.teamid });
            }
            db.SaveChanges();
            return Success("Players added");
        }

        //get students of a semester; section, discipline and gender narrow the list when given
        [HttpGet]
        public HttpResponseMessage studentList(int semsec, string sec = null, string descip = null, string Gender = null)
        {
            var query = db.Students.Where(s => s.semeno == semsec);
            if (!string.IsNullOrWhiteSpace(sec)) query = query.Where(s => s.section == sec);
            if (!string.IsNullOrWhiteSpace(descip)) query = query.Where(s => s.discipline == descip);
            if (!string.IsNullOrWhiteSpace(Gender)) query = query.Where(s => s.gender == Gender);
            return Success(query.OrderBy(s => s.name).Select(s => new { s.name, s.reg_no }).ToList());
        }

        //players of a team in the current session
        [HttpGet]
        public HttpResponseMessage getPlayerByTeamName(string teamName)
        {
            var session = CurrentSession();
            var sessionId = session == null ? 0 : session.id;
            return Success(db.Players.Where(p => p.Team.Tname == teamName && p.Team.session_id == sessionId)
                .Select(p => new { p.Student.name, p.reg_no, p.id }).ToList());
        }
    }
}
