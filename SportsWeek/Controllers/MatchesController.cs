using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class MatchesController : SportsApiController
    {
        private const string Undecided = "Yet to Decide";

        private object MatchList(IQueryable<Fixture> fixtures)
        {
            return (from f in fixtures
                    join t1 in db.Teams on f.team1_id equals (int?)t1.teamid into t1Teams
                    from t1 in t1Teams.DefaultIfEmpty()
                    join t2 in db.Teams on f.team2_id equals (int?)t2.teamid into t2Teams
                    from t2 in t2Teams.DefaultIfEmpty()
                    orderby f.matchDate, f.id
                    select new
                    {
                        fixture_id = f.id,
                        team1_name = t1.Tname ?? Undecided,
                        team2_name = t2.Tname ?? Undecided,
                        f.team1_id,
                        f.team2_id,
                        f.matchDate,
                        f.venue,
                        f.winner_id,
                        f.match_type,
                        sport_name = f.SessionSport.Sport.game,
                        sport_type = f.SessionSport.Sport.game_type
                    }).ToList();
        }

        //get match schedules of a sport in the current session
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage getMatches(string sportName)
        {
            var session = CurrentSession();
            if (session == null) return Fail(HttpStatusCode.NotFound, "No session found.");
            return Success(MatchList(db.Fixtures.Where(f =>
                f.SessionSport.session_id == session.id && f.SessionSport.Sport.game == sportName)));
        }

        //get match schedules of a sport in any session (an empty list when nothing is scheduled yet)
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage getMatchesbySessionSport(int sessionSportID)
        {
            return Success(MatchList(db.Fixtures.Where(f => f.sessionSport_id == sessionSportID)));
        }

        //set matches of the sport run by the logged-in event manager
        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage setSchedule(Fixture[] fixture)
        {
            var managed = ManagedSport();
            if (managed == null) return Fail(HttpStatusCode.NotFound, "No sport assigned yet");
            if (fixture == null || fixture.Length == 0) return Fail(HttpStatusCode.BadRequest, "Add at least one match.");

            var approved = ApprovedTeamIds(managed);
            foreach (var f in fixture)
            {
                var error = f == null ? "Match details are required." : CheckTeams(f.team1_id, f.team2_id, approved);
                if (error == null && f.matchDate == null) error = "Match date is required.";
                if (error == null && (string.IsNullOrWhiteSpace(f.venue) || f.venue.Length > 50)) error = "Venue is required (50 characters at most).";
                if (error == null && (string.IsNullOrWhiteSpace(f.match_type) || f.match_type.Length > 30)) error = "Match type is required.";
                if (error != null) return Fail(HttpStatusCode.BadRequest, error);

                db.Fixtures.Add(new Fixture
                {
                    team1_id = f.team1_id,
                    team2_id = f.team2_id,
                    matchDate = f.matchDate,
                    venue = f.venue.Trim(),
                    match_type = Rounds.Normalize(f.match_type),
                    sessionSport_id = managed.id
                });
            }
            db.SaveChanges();
            return Request.CreateResponse(HttpStatusCode.OK);
        }

        //matches of the logged-in event manager that have not started yet
        [HttpGet, Authorize(Roles = Staff)]
        public HttpResponseMessage AllScheduledFixtures()
        {
            var managed = ManagedSport();
            if (managed == null) return Fail(HttpStatusCode.NotFound, "No sport assigned yet");
            return Success(db.Fixtures
                .Where(f => f.winner_id == null && f.sessionSport_id == managed.id)
                .OrderBy(f => f.matchDate).ThenBy(f => f.id)
                .Select(f => new { f.id, f.team1_id, f.team2_id, f.matchDate, f.venue, f.sessionSport_id, f.match_type, f.winner_id })
                .ToList());
        }

        //set the teams of matches that have not started yet
        [HttpPut, Authorize(Roles = Staff)]
        public HttpResponseMessage UpdateFixture(Fixture[] fixtures)
        {
            if (fixtures == null || fixtures.Length == 0) return Fail(HttpStatusCode.BadRequest, "Select at least one match.");
            // Loaded once for all matches instead of once per match.
            var ids = fixtures.Where(f => f != null).Select(f => f.id).ToList();
            var saved = db.Fixtures.Include(f => f.SessionSport).Where(f => ids.Contains(f.id)).ToDictionary(f => f.id);
            var approvedBySport = saved.Values.Where(f => f.SessionSport != null).Select(f => f.SessionSport).Distinct()
                .ToDictionary(s => s.id, ApprovedTeamIds);
            foreach (var input in fixtures)
            {
                Fixture fixture = null;
                if (input == null || !saved.TryGetValue(input.id, out fixture) || fixture.SessionSport == null) return Fail(HttpStatusCode.NotFound, "Match not found.");
                if (!CanManage(fixture.sessionSport_id)) return Fail(HttpStatusCode.Forbidden, "You do not manage this match.");
                if (fixture.winner_id != null) return Fail(HttpStatusCode.Conflict, "The teams of a started match cannot be changed.");
                if (input.team1_id == null || input.team2_id == null) return Fail(HttpStatusCode.BadRequest, "Select both teams.");
                var error = CheckTeams(input.team1_id, input.team2_id, approvedBySport[fixture.SessionSport.id]);
                if (error != null) return Fail(HttpStatusCode.BadRequest, error);

                fixture.team1_id = input.team1_id;
                fixture.team2_id = input.team2_id;
            }
            db.SaveChanges();
            return Success("Fixtures updated successfully.");
        }

        //make winner id 0 so that front end show that match is being played
        [HttpPut, Authorize(Roles = Staff)]
        public HttpResponseMessage startMatch(int fixtureId)
        {
            Fixture fixture;
            var error = LoadOpenMatch(fixtureId, out fixture, mustBeStarted: false);
            if (error != null) return error;
            if (fixture.winner_id == null)
            {
                fixture.winner_id = MatchResult.InProgress;
                db.SaveChanges();
            }
            return Request.CreateResponse(HttpStatusCode.OK);
        }

        //put the winners of the latest finished round into the empty matches of the next round
        [HttpPut, Authorize(Roles = Staff)]
        public HttpResponseMessage AutoupdateFixtures()
        {
            var managed = ManagedSport();
            if (managed == null) return Fail(HttpStatusCode.NotFound, "No sport assigned yet");

            var all = db.Fixtures.Where(f => f.sessionSport_id == managed.id).OrderBy(f => f.id).ToList();
            foreach (var round in Rounds.FeedersLatestFirst)
            {
                var played = all.Where(f => Rounds.Normalize(f.match_type) == round).ToList();
                if (played.Count == 0 || !played.All(f => MatchResult.HasEnded(f.winner_id))) continue;

                var nextRound = Rounds.Next(round);
                var next = all.Where(f => Rounds.Normalize(f.match_type) == nextRound).ToList();
                var winners = played.Where(f => MatchResult.HasWinner(f.winner_id)).Select(f => f.winner_id).ToList();
                if (winners.Count != played.Count)
                {
                    return Fail(HttpStatusCode.Conflict, "A " + round + " match has no winner, so the next round cannot be filled.");
                }
                if (next.Count * 2 != winners.Count)
                {
                    return Fail(HttpStatusCode.Conflict, "The " + nextRound + " needs " + winners.Count / 2 + " match(es), but " + next.Count + " are scheduled.");
                }
                if (next.Any(f => f.team1_id != null || f.team2_id != null || f.winner_id != null))
                {
                    return Fail(HttpStatusCode.Conflict, "The " + nextRound + " teams are already set.");
                }
                for (var i = 0; i < next.Count; i++)
                {
                    next[i].team1_id = winners[i * 2];
                    next[i].team2_id = winners[i * 2 + 1];
                }
                db.SaveChanges();
                return Success(nextRound + " teams are set.");
            }
            return Fail(HttpStatusCode.NotFound, "No round is finished yet.");
        }

        //create the first round only, without dates
        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage AutocreateFixtures(int sessionSportId, string venue)
        {
            return CreateBracket(sessionSportId, venue, null, firstRoundOnly: true);
        }

        //create all rounds, without dates
        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage AutocreateFixture(int sessionSportId, string venue)
        {
            return CreateBracket(sessionSportId, venue, null, firstRoundOnly: false);
        }

        //create all rounds, with a match every 40 minutes
        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage AutocreateFixtureswithTime(int sessionSportId, string venue, DateTime initialDateTime)
        {
            return CreateBracket(sessionSportId, venue, initialDateTime, firstRoundOnly: false);
        }

        private HttpResponseMessage CreateBracket(int sessionSportId, string venue, DateTime? start, bool firstRoundOnly)
        {
            if (!CanManage(sessionSportId)) return Fail(HttpStatusCode.Forbidden, "You do not manage this sport.");
            if (string.IsNullOrWhiteSpace(venue) || venue.Length > 50) return Fail(HttpStatusCode.BadRequest, "Venue is required (50 characters at most).");
            var sessionSport = db.SessionSports.FirstOrDefault(s => s.id == sessionSportId);
            if (sessionSport == null) return Fail(HttpStatusCode.NotFound, "Sport not found.");
            if (db.Fixtures.Any(f => f.sessionSport_id == sessionSportId)) return Fail(HttpStatusCode.Conflict, "Matches already exist for this sport.");

            var random = new Random();
            var teams = ApprovedTeamIds(sessionSport).OrderBy(t => random.Next()).ToList();
            var rounds = Rounds.Bracket(teams.Count);
            if (rounds == null)
            {
                return Fail(HttpStatusCode.BadRequest, "A knock-out schedule needs 4, 8, 16 or 32 approved teams. There are " + teams.Count + ".");
            }

            var created = 0;
            foreach (var round in firstRoundOnly ? rounds.Take(1) : rounds)
            {
                for (var i = 0; i < round.Value; i++)
                {
                    var isFirstRound = round.Key == rounds[0].Key;
                    db.Fixtures.Add(new Fixture
                    {
                        match_type = round.Key,
                        sessionSport_id = sessionSportId,
                        venue = venue.Trim(),
                        matchDate = start == null ? (DateTime?)null : start.Value.AddMinutes(40 * created),
                        team1_id = isFirstRound ? teams[i * 2] : (int?)null,
                        team2_id = isFirstRound ? teams[i * 2 + 1] : (int?)null
                    });
                    created++;
                }
                // Saved round by round so ids follow the order of play, which AutoupdateFixtures relies on.
                db.SaveChanges();
            }
            return Success("Created " + created + " matches.");
        }

        private List<int> ApprovedTeamIds(SessionSport sport)
        {
            return db.Teams.Where(t => t.session_id == sport.session_id && t.sport_id == sport.sports_id && t.teamStatus == 1)
                .Select(t => t.teamid).ToList();
        }

        private static string CheckTeams(int? team1, int? team2, List<int> approved)
        {
            if (team1 != null && team1 == team2) return "A team cannot play against itself.";
            if ((team1 != null && !approved.Contains(team1.Value)) || (team2 != null && !approved.Contains(team2.Value)))
            {
                return "Only approved teams of this sport can be scheduled.";
            }
            return null;
        }
    }
}
