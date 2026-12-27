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
    public class CricketScoringController : SportsApiController
    {
        private const string UploadFolder = "~/uploads";
        private const string UploadUrl = "/uploads/";

        private CricketStats Stats
        {
            get { return new CricketStats(db); }
        }

        //add one delivery; the over and ball number are worked out here, not by the caller
        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage AddCricketScore(CricketbnbScoringDTO score)
        {
            if (score == null) return Fail(HttpStatusCode.BadRequest, "Score is required.");
            Fixture fixture;
            var openError = LoadOpenMatch(score.fixture_id, out fixture);
            if (openError != null) return openError;

            var extras = CricketRules.Canonical(score.extras, CricketRules.ExtraTypes);
            var wicket = CricketRules.Canonical(score.wicket_type, CricketRules.WicketTypes);
            var error = CheckDelivery(score, fixture, extras, wicket);
            if (error != null) return Fail(HttpStatusCode.BadRequest, error);

            byte[] image = null;
            if (!string.IsNullOrEmpty(score.image_Path))
            {
                image = ImageStore.DecodeDataUri(score.image_Path);
                if (image == null) return Fail(HttpStatusCode.BadRequest, "Choose a JPG, PNG, GIF or WebP image of 5 MB at most.");
            }

            var dismissed = db.deliveries.Any(d => d.fixture_id == fixture.id && d.dismissed_player_id != null &&
                (d.dismissed_player_id == score.striker_id || d.dismissed_player_id == score.non_striker_id));
            if (dismissed) return Fail(HttpStatusCode.Conflict, "The striker or non-striker is already out in this match.");

            var previous = Stats.ForFixture(fixture.id).Where(b => b.TeamId == score.team_id).ToList();
            // The screen says how many deliveries it knows about, so a double click or a second scorer cannot add one twice.
            if (score.deliveries_before != null && score.deliveries_before != previous.Count)
            {
                return Fail(HttpStatusCode.Conflict, "The score has changed in the meantime. Reload the page and try again.");
            }
            var legalBalls = previous.Count(b => CricketRules.IsLegalBall(b.Extras));

            var delivery = new delivery
            {
                fixture_id = fixture.id,
                team_id = score.team_id,
                over_number = legalBalls / 6,
                ball_number = legalBalls % 6 + 1,
                runs_scored = score.runs_scored,
                striker_id = score.striker_id,
                non_striker_id = score.non_striker_id,
                bowler_id = score.bowler_id,
                extras = extras == "" ? null : extras,
                extra_runs = score.extra_runs,
                wicket_type = wicket == "" ? null : wicket,
                dismissed_player_id = wicket == "" ? null : score.dismissed_player_id,
                fielder_id = wicket == "" || score.fielder_id == 0 ? null : score.fielder_id
            };
            if (image != null)
            {
                delivery.delivery_Image.Add(new delivery_Image { image_path = UploadUrl + ImageStore.Save(image, UploadFolder) });
            }
            db.deliveries.Add(delivery);
            db.SaveChanges();
            return Success(Innings(fixture.id, score.team_id));
        }

        private string CheckDelivery(CricketbnbScoringDTO s, Fixture fixture, string extras, string wicket)
        {
            if (s.team_id != fixture.team1_id && s.team_id != fixture.team2_id) return "The batting team is not part of this match.";
            if (s.striker_id == s.non_striker_id) return "Striker and non-striker cannot be the same.";

            var bowlingTeam = s.team_id == fixture.team1_id ? fixture.team2_id : fixture.team1_id;
            if (db.Players.Count(p => p.team_id == s.team_id && (p.id == s.striker_id || p.id == s.non_striker_id)) != 2)
                return "Select a striker and non-striker from the batting team.";
            if (!db.Players.Any(p => p.team_id == bowlingTeam && p.id == s.bowler_id)) return "Select a bowler from the bowling team.";
            var fielder = s.fielder_id ?? 0;
            if (fielder != 0 && !db.Players.Any(p => p.team_id == bowlingTeam && p.id == fielder)) return "The fielder must be in the bowling team.";

            if (extras == null) return "Select a valid extra.";
            if (wicket == null) return "Select a valid way of getting out.";
            if (s.runs_scored < 0 || s.runs_scored > 7 || s.extra_runs < 0 || s.extra_runs > 8) return "Enter a valid number of runs.";
            if (extras == "" && s.extra_runs != 0) return "Select the type of extra.";
            if (extras != "" && !CricketRules.IsNoBall(extras) && s.runs_scored != 0) return "Runs off the bat are not possible with this extra.";
            if ((CricketRules.IsNoBall(extras) || CricketRules.IsWide(extras)) && s.extra_runs < 1) return "A wide or no-ball gives at least one extra run.";
            if (wicket != "")
            {
                if (!CricketRules.IsWicketPossible(wicket, extras)) return wicket + " is not possible on this delivery.";
                if (s.dismissed_player_id != s.striker_id && s.dismissed_player_id != s.non_striker_id) return "Select the player who is out.";
                if (wicket != "Run Out" && s.dismissed_player_id != s.striker_id) return "Only the striker can be out this way.";
            }
            return null;
        }

        private object Innings(int fixtureId, int? teamId)
        {
            var balls = Stats.ForFixture(fixtureId).Where(b => b.TeamId == teamId).ToList();
            var legalBalls = balls.Count(b => CricketRules.IsLegalBall(b.Extras));
            var last = db.deliveries.Where(d => d.fixture_id == fixtureId && d.team_id == teamId).OrderByDescending(d => d.id)
                .Select(d => new { d.striker_id, d.non_striker_id, d.bowler_id }).FirstOrDefault();
            return new
            {
                team_id = teamId,
                runs = CricketRules.TotalRuns(balls),
                wickets = balls.Count(b => !string.IsNullOrEmpty(b.WicketType)),
                over = legalBalls / 6,
                ball = legalBalls % 6 + 1,
                overs = CricketRules.FormatOvers(legalBalls),
                deliveries = balls.Count,
                dismissed = db.deliveries.Where(d => d.fixture_id == fixtureId && d.team_id == teamId && d.dismissed_player_id != null)
                    .Select(d => d.dismissed_player_id).ToList(),
                last
            };
        }

        //where both innings stand, so scoring can continue after a page reload
        [HttpGet, AllowAnonymous]
        public HttpResponseMessage inningsState(int fixtureId)
        {
            var fixture = db.Fixtures.FirstOrDefault(f => f.id == fixtureId);
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Match not found.");
            return Success(new[] { Innings(fixtureId, fixture.team1_id), Innings(fixtureId, fixture.team2_id) });
        }

        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage AddMotm(ManOfTheMatch motm)
        {
            var fixture = motm == null ? null : db.Fixtures.FirstOrDefault(f => f.id == motm.fixture_id);
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Match not found.");
            if (!CanManage(fixture.sessionSport_id)) return Fail(HttpStatusCode.Forbidden, "You do not manage this match.");
            if (motm.player_id == null || !ArePlayersInMatch(fixture, motm.player_id)) return Fail(HttpStatusCode.BadRequest, "Select a player of this match.");
            var image = ImageStore.DecodeDataUri(motm.image_path);
            if (image == null) return Fail(HttpStatusCode.BadRequest, "Choose a JPG, PNG, GIF or WebP image of 5 MB at most.");

            var saved = db.ManOfTheMatches.FirstOrDefault(m => m.fixture_id == fixture.id);
            if (saved == null) saved = db.ManOfTheMatches.Add(new ManOfTheMatch { fixture_id = fixture.id });
            saved.player_id = motm.player_id;
            saved.image_path = UploadUrl + ImageStore.Save(image, UploadFolder);
            db.SaveChanges();
            return Success("Man of the Match added successfully.");
        }

        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage getMatchScore(int matchId)
        {
            var fixture = db.Fixtures.FirstOrDefault(f => f.id == matchId);
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Match not found.");
            var balls = Stats.ForFixture(matchId);
            var names = Stats.PlayerNames(balls.SelectMany(b => new[] { b.StrikerId ?? 0, b.BowlerId ?? 0 }));
            var team1Name = fixture.Team == null ? "Yet to Decide" : fixture.Team.Tname;
            var team2Name = fixture.Team1 == null ? "Yet to Decide" : fixture.Team1.Tname;

            return Success(new
            {
                team1Name,
                team2Name,
                PlayersScore = new
                {
                    team1Score = BattingCard(balls, names, fixture.team1_id, team1Name),
                    team2Score = BattingCard(balls, names, fixture.team2_id, team2Name)
                },
                RunwithExtra = new
                {
                    team1Total = Total(balls, matchId, fixture.team1_id, team1Name),
                    team2Total = Total(balls, matchId, fixture.team2_id, team2Name)
                },
                bowlingStats = BowlingCards(balls, names, fixture, team1Name, team2Name),
                winnerId = fixture.winner_id
            });
        }

        private static List<object> BattingCard(List<Ball> balls, Dictionary<int, string> names, int? teamId, string teamName)
        {
            return CricketRules.Batting(balls.Where(b => b.TeamId == teamId)).Select(b => (object)new
            {
                teamid = teamId,
                teamName,
                striker_id = b.PlayerId,
                Batsman = CricketStats.NameOf(names, b.PlayerId),
                runs = b.Runs,
                balls = b.BallsFaced
            }).ToList();
        }

        private static List<object> Total(List<Ball> balls, int matchId, int? teamId, string teamName)
        {
            var innings = balls.Where(b => b.TeamId == teamId).ToList();
            return new List<object>
            {
                new
                {
                    id = matchId,
                    teamid = teamId,
                    teamName,
                    runs = CricketRules.TotalRuns(innings),
                    wickets = innings.Count(b => !string.IsNullOrEmpty(b.WicketType)),
                    overs = CricketRules.FormatOvers(innings.Count(b => CricketRules.IsLegalBall(b.Extras)))
                }
            };
        }

        private static object BowlingCards(List<Ball> balls, Dictionary<int, string> names, Fixture fixture, string team1Name, string team2Name)
        {
            // A team bowls while the other one bats.
            return new
            {
                team1Stats = BowlingCard(balls.Where(b => b.TeamId == fixture.team2_id), names, fixture.team1_id, team1Name),
                team2Stats = BowlingCard(balls.Where(b => b.TeamId == fixture.team1_id), names, fixture.team2_id, team2Name)
            };
        }

        private static List<object> BowlingCard(IEnumerable<Ball> balls, Dictionary<int, string> names, int? teamId, string teamName)
        {
            return CricketRules.Bowling(balls).Select(b => (object)new
            {
                team_id = teamId,
                team_name = teamName,
                player_id = b.PlayerId,
                player_name = CricketStats.NameOf(names, b.PlayerId),
                runs_conceeded = b.RunsConceded,
                overs = b.Overs,
                wickets_taken = b.Wickets
            }).ToList();
        }

        //fetch bowlers and overs with wickets of a match
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage bowlingStatsPerMatch(int fixtureId)
        {
            var fixture = db.Fixtures.FirstOrDefault(f => f.id == fixtureId);
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Match not found.");
            var balls = Stats.ForFixture(fixtureId);
            return Success(BowlingCards(balls, Stats.PlayerNames(balls.Select(b => b.BowlerId ?? 0)), fixture,
                fixture.Team == null ? "" : fixture.Team.Tname, fixture.Team1 == null ? "" : fixture.Team1.Tname));
        }

        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage topWicketTaker(int sessionId)
        {
            return Success(Stats.TopWicketTakers(Stats.ForSession(sessionId)));
        }

        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage topScorer(int sessionId)
        {
            return Success(Stats.TopScorers(Stats.ForSession(sessionId)));
        }

        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage BestPlayer(int sessionId)
        {
            return Success(Stats.BestPlayers(Stats.ForSession(sessionId)));
        }

        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage ballByballData(int specificFixtureId)
        {
            var fixture = db.Fixtures.Where(f => f.id == specificFixtureId).Select(f => new { f.team1_id, f.team2_id }).FirstOrDefault();
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Match not found.");

            var deliveries = db.deliveries.Where(d => d.fixture_id == specificFixtureId)
                .OrderBy(d => d.over_number).ThenBy(d => d.ball_number).ThenBy(d => d.id)
                .Select(d => new
                {
                    d.team_id, d.over_number, d.ball_number, d.striker_id, d.non_striker_id, d.bowler_id,
                    d.runs_scored, d.extras, d.extra_runs, d.wicket_type, d.dismissed_player_id, d.fielder_id
                }).ToList();
            var names = Stats.PlayerNames(deliveries.SelectMany(d => new[]
            {
                d.striker_id ?? 0, d.non_striker_id ?? 0, d.bowler_id ?? 0, d.dismissed_player_id ?? 0, d.fielder_id ?? 0
            }));

            var balls = deliveries.Select(d => new BallByBallDto
            {
                Over = d.over_number ?? 0,
                Ball = d.ball_number ?? 0,
                Striker = CricketStats.NameOf(names, d.striker_id),
                NonStriker = CricketStats.NameOf(names, d.non_striker_id),
                Bowler = CricketStats.NameOf(names, d.bowler_id),
                BatsmanRuns = d.runs_scored ?? 0,
                ExtraRuns = d.extra_runs ?? 0,
                ExtraType = d.extras ?? "None",
                IsWicket = !string.IsNullOrEmpty(d.wicket_type),
                WicketType = d.wicket_type ?? "None",
                DismissedPlayer = CricketStats.NameOf(names, d.dismissed_player_id, "None"),
                Fielder = CricketStats.NameOf(names, d.fielder_id, null),
                TeamId = d.team_id ?? 0
            }).ToList();
            return Success(new
            {
                team1 = balls.Where(b => b.TeamId == fixture.team1_id).ToList(),
                team2 = balls.Where(b => b.TeamId == fixture.team2_id).ToList()
            });
        }

        //pictures of a match with the man of the match
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage GetImagePath(int fixid)
        {
            var images = db.delivery_Image.Where(i => i.delivery.fixture_id == fixid)
                .OrderBy(i => i.delivery_id)
                .Select(i => new
                {
                    i.image_path, d = i.delivery
                }).ToList();
            var names = Stats.PlayerNames(images.SelectMany(i => new[]
            {
                i.d.striker_id ?? 0, i.d.non_striker_id ?? 0, i.d.bowler_id ?? 0, i.d.dismissed_player_id ?? 0, i.d.fielder_id ?? 0
            }));
            var deliveryImages = images.Select(i => new
            {
                imagepath = i.image_path,
                deliveriesid = i.d.id,
                score = (i.d.runs_scored ?? 0).ToString(),
                wicket = i.d.wicket_type,
                OverNumber = i.d.over_number,
                BallNumber = i.d.ball_number,
                StrikerId = i.d.striker_id,
                StrikerName = CricketStats.NameOf(names, i.d.striker_id),
                NonStrikerId = i.d.non_striker_id,
                NonStrikerName = CricketStats.NameOf(names, i.d.non_striker_id),
                BowlerId = i.d.bowler_id,
                BowlerName = CricketStats.NameOf(names, i.d.bowler_id),
                DismissedPlayerId = i.d.dismissed_player_id,
                DismissedPlayerName = CricketStats.NameOf(names, i.d.dismissed_player_id),
                FielderId = i.d.fielder_id,
                FielderName = CricketStats.NameOf(names, i.d.fielder_id)
            }).ToList();

            var motm = db.ManOfTheMatches.Where(m => m.fixture_id == fixid).OrderByDescending(m => m.id)
                .Select(m => new { m.image_path, m.player_id, m.Player.Student }).FirstOrDefault();
            var playerDetails = new List<object>();
            if (motm != null && motm.Student != null)
            {
                var balls = Stats.ForFixture(fixid);
                playerDetails.Add(new
                {
                    studentreg = motm.Student.reg_no,
                    motm.Student.name,
                    motm.Student.section,
                    semno = motm.Student.semeno,
                    motm.Student.discipline,
                    runsscored = balls.Where(b => b.StrikerId == motm.player_id).Sum(b => b.Runs ?? 0),
                    wickets_taken = balls.Count(b => b.BowlerId == motm.player_id && CricketRules.IsBowlerWicket(b.WicketType))
                });
            }
            return Success(new
            {
                MOMimagepath = motm == null ? null : motm.image_path,
                playerDetails,
                Deliveryimages = deliveryImages
            });
        }
    }
}
