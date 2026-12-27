using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.DTOs;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class ScoringController : SportsApiController
    {
        private const int MaxScore = 999;

        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage matchScores(int matchId)
        {
            var fixture = db.Fixtures.FirstOrDefault(m => m.id == matchId);
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Fixture not found.");

            var comment = db.Comments.Where(c => c.fixture_id == matchId).Select(c => c.comments).FirstOrDefault();
            var details = new List<object>();

            var goals = db.GoalBaseScores.Where(g => g.fixture_id == matchId)
                .Select(g => new { TeamId = g.team_id, g.goals }).ToList();
            if (goals.Any()) details.Add(new { Type = "Goal-Based Scoring", Score = goals });

            var sets = db.PointsBaseScores.Where(p => p.fixture_id == matchId)
                .Select(p => new { TeamId = p.team_id, p.setsWon }).ToList();
            if (sets.Any()) details.Add(new { Type = "Point-Based Scoring", Score = sets });

            return Success(new
            {
                Fixture = new
                {
                    fixture.id,
                    fixture.team1_id,
                    fixture.team2_id,
                    fixture.matchDate,
                    fixture.venue,
                    winner = fixture.winner_id,
                    Team1Name = fixture.team1_id == null ? "Yet to Decide" : fixture.Team.Tname,
                    Team2Name = fixture.team2_id == null ? "Yet to Decide" : fixture.Team1.Tname,
                    Comments = comment ?? "No commentary"
                },
                ScoreDetails = details
            });
        }

        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage AddOrUpdateGoalBasedScore(GoalBaseDTO input)
        {
            if (input == null || input.goals < 0 || input.goals > MaxScore) return Fail(HttpStatusCode.BadRequest, "Enter a valid number of goals.");
            Fixture fixture;
            var error = LoadOpenMatch(input.fixture_id, out fixture);
            if (error != null) return error;
            if (!IsPlaying(fixture, input.teamid)) return Fail(HttpStatusCode.BadRequest, "The team is not part of this match.");

            var score = db.GoalBaseScores.FirstOrDefault(s => s.fixture_id == fixture.id && s.team_id == input.teamid);
            if (score == null)
            {
                score = db.GoalBaseScores.Add(new GoalBaseScore { fixture_id = fixture.id, team_id = input.teamid });
            }
            score.goals = input.goals;
            db.SaveChanges();
            return Success("Score updated successfully");
        }

        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage AddOrUpdatePointBasedScore(PointBaseDTO input)
        {
            if (input == null || input.setsWon < 0 || input.setsWon > MaxScore) return Fail(HttpStatusCode.BadRequest, "Enter a valid number of sets.");
            Fixture fixture;
            var error = LoadOpenMatch(input.fixture_id, out fixture);
            if (error != null) return error;
            if (!IsPlaying(fixture, input.teamid)) return Fail(HttpStatusCode.BadRequest, "The team is not part of this match.");

            var score = db.PointsBaseScores.FirstOrDefault(s => s.fixture_id == fixture.id && s.team_id == input.teamid);
            if (score == null)
            {
                score = db.PointsBaseScores.Add(new PointsBaseScore { fixture_id = fixture.id, team_id = input.teamid });
            }
            score.setsWon = input.setsWon;
            db.SaveChanges();
            return Success("Score updated successfully");
        }

        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage UpdateCricketWinner([FromBody] int fixtureId, int? tieWinnerId = null)
        {
            Fixture fixture;
            var error = LoadOpenMatch(fixtureId, out fixture);
            if (error != null) return error;
            var balls = new CricketStats(db).ForFixture(fixtureId);
            var team1 = balls.Where(b => b.TeamId == fixture.team1_id).ToList();
            var team2 = balls.Where(b => b.TeamId == fixture.team2_id).ToList();
            if (!team1.Any() || !team2.Any()) return Fail(HttpStatusCode.Conflict, "Both teams must bat before the match can end.");
            return Finish(fixture, CricketRules.TotalRuns(team1), CricketRules.TotalRuns(team2), tieWinnerId);
        }

        [HttpPut, Authorize(Roles = Staff)]
        public HttpResponseMessage UpdateGoalBasedWinner([FromBody] int fixtureId, int? tieWinnerId = null)
        {
            Fixture fixture;
            var error = LoadOpenMatch(fixtureId, out fixture);
            if (error != null) return error;
            var scores = db.GoalBaseScores.Where(s => s.fixture_id == fixtureId).ToList();
            var team1 = scores.FirstOrDefault(s => s.team_id == fixture.team1_id);
            var team2 = scores.FirstOrDefault(s => s.team_id == fixture.team2_id);
            if (team1 == null || team2 == null) return Fail(HttpStatusCode.Conflict, "Save the score of both teams first.");
            return Finish(fixture, team1.goals, team2.goals, tieWinnerId);
        }

        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage UpdatePointBasedWinner([FromBody] int fixtureId, int? tieWinnerId = null)
        {
            Fixture fixture;
            var error = LoadOpenMatch(fixtureId, out fixture);
            if (error != null) return error;
            var scores = db.PointsBaseScores.Where(s => s.fixture_id == fixtureId).ToList();
            var team1 = scores.FirstOrDefault(s => s.team_id == fixture.team1_id);
            var team2 = scores.FirstOrDefault(s => s.team_id == fixture.team2_id);
            if (team1 == null || team2 == null) return Fail(HttpStatusCode.Conflict, "Save the score of both teams first.");
            return Finish(fixture, team1.setsWon, team2.setsWon, tieWinnerId);
        }

        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage UpdateTurnBasedWinner(TurnBaseDTO input)
        {
            if (input == null) return Fail(HttpStatusCode.BadRequest, "Select the winner.");
            Fixture fixture;
            var error = LoadOpenMatch(input.fixture_id, out fixture);
            if (error != null) return error;
            if (!IsPlaying(fixture, input.winner_id)) return Fail(HttpStatusCode.BadRequest, "The winner must be one of the two teams.");
            return SaveResult(fixture, input.winner_id);
        }

        private static bool IsPlaying(Fixture fixture, int teamId)
        {
            return fixture.team1_id == teamId || fixture.team2_id == teamId;
        }

        /// <summary>League matches may end level. A knock-out match needs the winner of the tie-break.</summary>
        private HttpResponseMessage Finish(Fixture fixture, int team1Score, int team2Score, int? tieWinnerId)
        {
            var result = MatchResult.Decide(fixture.team1_id, team1Score, fixture.team2_id, team2Score);
            if (result == MatchResult.Draw && Rounds.IsKnockout(fixture.match_type))
            {
                if (tieWinnerId == null)
                {
                    return Request.CreateResponse(HttpStatusCode.Conflict, new
                    {
                        Message = "The scores are level. Choose which team won the tie-break.",
                        needsTieBreak = true
                    });
                }
                if (!IsPlaying(fixture, tieWinnerId.Value)) return Fail(HttpStatusCode.BadRequest, "The winner must be one of the two teams.");
                result = tieWinnerId.Value;
            }
            return SaveResult(fixture, result);
        }

        private HttpResponseMessage SaveResult(Fixture fixture, int result)
        {
            fixture.winner_id = result;
            // People following this match see it as new again.
            foreach (var notification in db.Notifications.Where(n => n.fixture_id == fixture.id))
            {
                notification.isRead = 0;
            }
            db.SaveChanges();
            return Success(new { winner_id = result });
        }
    }
}
