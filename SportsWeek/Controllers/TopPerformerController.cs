using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Infrastructure;

namespace SportsWeek.Controllers
{
    public class TopPerformerController : SportsApiController
    {
        private class PlayerMatch
        {
            public int Fixtureid;
            public string Team1Name;
            public string Team2Name;
            public string SportName;
            public string ScoringType;
            public int totalRuns;
            public int totalWickets;
            public int totalGoals;
        }

        private object TopGoalScorers(int sessionId)
        {
            return db.Match_Events
                .Where(e => e.event_type == "Goal" && e.player_id != null && e.SessionSport.session_id == sessionId)
                .GroupBy(e => new { e.player_id, e.Player.Student.name })
                .Select(g => new { playerId = g.Key.player_id, PlayerName = g.Key.name, goalsScored = g.Count() })
                .OrderByDescending(g => g.goalsScored).ThenBy(g => g.PlayerName).Take(3).ToList();
        }

        //top goal scorers of a session
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage topPerformers(int sessionId)
        {
            return Success(TopGoalScorers(sessionId));
        }

        //winners, runners-up and best players of a session
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage sessionGistforAdmin(int sessionId)
        {
            var finals = db.Fixtures
                .Where(f => f.SessionSport.session_id == sessionId && f.winner_id > 0 && f.team1_id != null && f.team2_id != null)
                .Select(f => new
                {
                    f.match_type, f.sessionSport_id, sportName = f.SessionSport.Sport.game, eventManager = f.SessionSport.User.name,
                    f.team1_id, f.team2_id, f.winner_id, team1 = f.Team.Tname, team2 = f.Team1.Tname
                }).ToList()
                .Where(f => Rounds.Normalize(f.match_type) == Rounds.Final)
                .Select(f => new
                {
                    sessionSportId = f.sessionSport_id,
                    f.sportName,
                    f.eventManager,
                    winnerId = f.winner_id,
                    loserId = f.winner_id == f.team1_id ? f.team2_id : f.team1_id,
                    winnerName = f.winner_id == f.team1_id ? f.team1 : f.team2,
                    loserName = f.winner_id == f.team1_id ? f.team2 : f.team1
                }).ToList();

            var stats = new CricketStats(db);
            var balls = stats.ForSession(sessionId);
            return Success(new
            {
                finalList = finals,
                topScorer = stats.TopScorers(balls),
                bestPlaye = stats.BestPlayers(balls),
                wicketTaker = stats.TopWicketTakers(balls),
                goalScoere = TopGoalScorers(sessionId)
            });
        }

        //teams of a student, and their matches in the current session
        [HttpGet]
        public HttpResponseMessage GetUserTeams(string regno)
        {
            var student = db.Students.Where(s => s.reg_no == regno)
                .Select(s => new { s.name, s.reg_no, s.discipline, s.section, s.semeno }).ToList();
            if (!student.Any()) return Fail(HttpStatusCode.NotFound, "Student data not found.");
            var session = CurrentSession();
            if (session == null) return Fail(HttpStatusCode.NotFound, "No sessions found.");
            var teamIds = db.Players.Where(p => p.reg_no == regno).Select(p => p.team_id).ToList();
            if (!teamIds.Any()) return Fail(HttpStatusCode.NotFound, "This student is not part of any team.");

            var fixtures = db.Fixtures
                .Where(f => f.SessionSport.session_id == session.id && f.team1_id != null && f.team2_id != null &&
                            (teamIds.Contains(f.team1_id ?? 0) || teamIds.Contains(f.team2_id ?? 0)))
                .OrderBy(f => f.matchDate)
                .Select(f => new
                {
                    f.id, f.team1_id, f.team2_id, team1 = f.Team.Tname, team2 = f.Team1.Tname,
                    f.matchDate, f.venue, f.winner_id, sport = f.SessionSport.Sport.game
                }).ToList()
                .Select(f => new
                {
                    fixtureid = f.id,
                    team1id = f.team1_id,
                    team2id = f.team2_id,
                    team1name = f.team1,
                    team2name = f.team2,
                    matchdate = f.matchDate,
                    f.venue,
                    sportname = f.sport,
                    winnerteam = f.winner_id == MatchResult.Draw ? "Draw"
                        : !MatchResult.HasWinner(f.winner_id) ? "NotDecided"
                        : f.winner_id == f.team1_id ? f.team1 : f.team2
                }).ToList();
            var teams = db.Teams.Where(t => teamIds.Contains(t.teamid))
                .Select(t => new { teamname = t.Tname, hasFixtures = t.Fixtures.Any() || t.Fixtures1.Any() }).ToList();
            return Success(new { Fixtures = fixtures, Teams = teams, userData = student });
        }

        /// <summary>What a student did in every match of a session, or null when they never played.</summary>
        private List<PlayerMatch> LoadPlayerMatches(string regNo, int? sessionId)
        {
            var players = db.Players.Where(p => p.reg_no == regNo).Select(p => new { p.id, p.team_id }).ToList();
            if (!players.Any()) return null;
            if (sessionId == null)
            {
                var session = CurrentSession();
                sessionId = session == null ? 0 : session.id;
            }
            var teamIds = players.Select(p => p.team_id).ToList();
            var playerIds = players.Select(p => p.id).ToList();

            var matches = db.Fixtures
                .Where(f => f.SessionSport.session_id == sessionId &&
                            (teamIds.Contains(f.team1_id ?? 0) || teamIds.Contains(f.team2_id ?? 0)))
                .OrderBy(f => f.matchDate)
                .Select(f => new PlayerMatch
                {
                    Fixtureid = f.id,
                    Team1Name = f.Team.Tname ?? "Yet to Decide",
                    Team2Name = f.Team1.Tname ?? "Yet to Decide",
                    SportName = f.SessionSport.Sport.game,
                    ScoringType = f.SessionSport.Sport.scoring_type
                }).ToList();
            var balls = new CricketStats(db).ForPlayers(playerIds, sessionId);
            var goals = db.Match_Events
                .Where(e => e.event_type == "Goal" && e.SessionSport.session_id == sessionId && playerIds.Contains(e.player_id ?? 0))
                .Select(e => e.fixture_id).ToList();
            foreach (var match in matches)
            {
                var own = balls.Where(b => b.FixtureId == match.Fixtureid).ToList();
                match.totalRuns = own.Where(b => playerIds.Contains(b.StrikerId ?? 0)).Sum(b => b.Runs ?? 0);
                match.totalWickets = own.Count(b => playerIds.Contains(b.BowlerId ?? 0) && CricketRules.IsBowlerWicket(b.WicketType));
                match.totalGoals = goals.Count(g => g == match.Fixtureid);
            }
            return matches;
        }

        //totals of a student in a session (the current one when none is given)
        [HttpGet]
        public HttpResponseMessage GetplayerPerformancebysession(string regNo, int? sessionId = null)
        {
            var matches = LoadPlayerMatches(regNo, sessionId);
            if (matches == null) return Fail(HttpStatusCode.NotFound, "Player not found.");
            return Success(new
            {
                Crickettotalruns = matches.Sum(m => m.totalRuns),
                Crickettotalwickets = matches.Sum(m => m.totalWickets),
                totalCricketMatches = matches.Count(m => m.ScoringType == "Cricket"),
                totalFootballMatches = matches.Count(m => m.ScoringType == "goalbase"),
                FootballGoals = matches.Sum(m => m.totalGoals)
            });
        }

        //match by match figures of a student in a session (the current one when none is given)
        [HttpGet]
        public HttpResponseMessage Getplayerrunsbybymatches(string regNo, int? sessionId = null)
        {
            var matches = LoadPlayerMatches(regNo, sessionId);
            if (matches == null) return Fail(HttpStatusCode.NotFound, "Player not found.");
            return Success(matches.Select(m => new
            {
                m.Fixtureid, m.Team1Name, m.Team2Name, m.SportName, m.totalRuns, m.totalWickets, m.totalGoals
            }));
        }
    }
}
