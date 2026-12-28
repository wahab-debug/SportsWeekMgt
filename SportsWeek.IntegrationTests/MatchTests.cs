using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using Xunit;

namespace SportsWeek.IntegrationTests
{
    public class MatchTests : IClassFixture<Tournament>
    {
        private readonly Tournament tournament;

        public MatchTests(Tournament tournament)
        {
            this.tournament = tournament;
        }

        [Fact]
        public void Football_match_from_enrolment_to_result()
        {
            var football = tournament.Football;
            var manager = football.Manager;
            var reds = tournament.Enrol(football, "Reds", 5, 1);
            var blues = tournament.Enrol(football, "Blues", 6, 13);
            manager.Post("matches/setSchedule", new[]
            {
                new { team1_id = reds.Id, team2_id = blues.Id, matchDate = "2027-01-18T10:00", venue = "Ground", match_type = "Final" }
            }).ExpectOk();
            var match = (int)tournament.Matches(football).Single()["fixture_id"];

            Goals(manager, reds.Id, match, 1).Expect(HttpStatusCode.Conflict); // not started
            tournament.Cricket.Manager.Put("matches/startMatch?fixtureId=" + match).Expect(HttpStatusCode.Forbidden);
            manager.Put("matches/startMatch?fixtureId=" + match).ExpectOk();
            Goals(tournament.Cricket.Manager, reds.Id, match, 1).Expect(HttpStatusCode.Forbidden);
            Goals(manager, reds.Id, match, -1).Expect(HttpStatusCode.BadRequest);
            Goals(manager, reds.Id, match, 2).ExpectOk();
            Goals(manager, blues.Id, match, 1).ExpectOk();

            // Only real pictures are accepted, and they are served as pictures.
            manager.Upload("fixtureimages/uploadimage?fixturesId=" + match, "a.png", Encoding.ASCII.GetBytes("<%@ Page %> not a picture")).Expect(HttpStatusCode.BadRequest);
            var path = (string)manager.Upload("fixtureimages/uploadimage?fixturesId=" + match, "a.png", Tournament.Png).ExpectOk().Json[0];
            var picture = Api.Visitor.Send(new HttpRequestMessage(HttpMethod.Get, "/Resources" + path)).ExpectOk();
            Assert.Equal("image/png", picture.Header("Content-Type"));
            Assert.Equal(Tournament.Png, picture.Body);
            manager.Post("MatchEvents/AddMatchEvents?ImgPath=" + Uri.EscapeDataString(path),
                new { fixture_id = match, event_type = "Goal", player_id = reds.Players[0], secondary_player_id = reds.Players[1] }).ExpectOk();
            Assert.Equal(path, (string)Api.Visitor.Get("MatchEvents/getMatchEvents?matchId=" + match).ExpectOk().Json[0]["image_path"]);

            Assert.Equal(reds.Id, (int)manager.Put("scoring/UpdateGoalBasedWinner", match).ExpectOk().Json["winner_id"]);
            Goals(manager, blues.Id, match, 5).Expect(HttpStatusCode.Conflict); // over
            var score = Api.Visitor.Get("scoring/matchScores?matchId=" + match).ExpectOk().Json;
            Assert.Equal(reds.Id, (int)score["Fixture"]["winner"]);
            Assert.Equal(new[] { 2, 1 }, new[] { reds.Id, blues.Id }.Select(t => (int)score["ScoreDetails"][0]["Score"].First(s => (int)s["TeamId"] == t)["goals"]));
        }

        [Fact]
        public void Cricket_knock_out_from_schedule_to_champion()
        {
            var cricket = tournament.Cricket;
            var manager = cricket.Manager;
            var teams = new[] { "Lions", "Tigers", "Bears", "Wolves" }
                .Select((name, i) => tournament.Enrol(cricket, name, i + 1, 1 + i * 12)).ToDictionary(t => t.Id);
            manager.Post("matches/AutocreateFixtureswithTime?sessionSportId=" + cricket.OfferId + "&venue=Ground&initialDateTime=2027-01-17T09:00:00").ExpectOk();
            var matches = tournament.Matches(cricket);
            Assert.Equal(new[] { "Semi Final", "Semi Final", "Final" }, matches.Select(m => (string)m["match_type"]));
            manager.Put("matches/startMatch?fixtureId=" + (int)matches[2]["fixture_id"]).Expect(HttpStatusCode.Conflict); // teams not known

            // A followed match shows up for this student only.
            var first = (int)matches[0]["fixture_id"];
            Api.Student(1).Post("Notifications/addNotification", new { fixture_id = first }).ExpectOk();
            Assert.Equal(new[] { first }, Api.Student(1).Get("Notifications/followedMatches").ExpectOk().Json.Select(id => (int)id));
            Assert.Empty(Api.Student(2).Get("Notifications/followedMatches").ExpectOk().Json);

            // First semi-final: extras and wickets, then a tie that needs a tie-break.
            var a = teams[(int)matches[0]["team1_id"]];
            var b = teams[(int)matches[0]["team2_id"]];
            manager.Put("matches/startMatch?fixtureId=" + first).ExpectOk();
            Ball(first, a, b, runs: 4).ExpectOk();
            var state = Ball(first, a, b, runs: 0, extras: "Wide", extraRuns: 3).ExpectOk().Json;
            Assert.Equal(2, (int)state["ball"]); // a wide is bowled again
            Ball(first, a, b, wicket: "Bowled").ExpectOk();
            Ball(first, a, b, runs: 1).Expect(HttpStatusCode.Conflict); // the batsman is out
            Ball(first, a, b, runs: 1, deliveriesBefore: 0).Expect(HttpStatusCode.Conflict); // another screen scored in between
            Ball(first, b, a, runs: 6).ExpectOk();
            var total = (int)Ball(first, a, b, runs: 0, striker: 1).ExpectOk().Json["runs"];
            Ball(first, b, a, runs: total - 6).ExpectOk();
            var tie = manager.Post("scoring/UpdateCricketWinner", first).Expect(HttpStatusCode.Conflict).Json;
            Assert.True((bool)tie["needsTieBreak"]);
            Assert.Equal(b.Id, (int)manager.Post("scoring/UpdateCricketWinner?tieWinnerId=" + b.Id, first).ExpectOk().Json["winner_id"]);

            // Second semi-final, then the winners meet in the final.
            var second = (int)matches[1]["fixture_id"];
            var c = teams[(int)matches[1]["team1_id"]];
            var d = teams[(int)matches[1]["team2_id"]];
            Play(manager, second, c, d);
            manager.Put("matches/AutoupdateFixtures").ExpectOk();
            var final = tournament.Matches(cricket)[2];
            Assert.Equal(new[] { b.Id, c.Id }, new[] { (int)final["team1_id"], (int)final["team2_id"] });
            Play(manager, (int)final["fixture_id"], c, b);
            Assert.Equal(c.Id, (int)tournament.Matches(cricket)[2]["winner_id"]);
        }

        private static Answer Goals(Api manager, int team, int match, int goals)
        {
            return manager.Post("scoring/AddOrUpdateGoalBasedScore", new { teamid = team, goals, fixture_id = match });
        }

        private static void Play(Api manager, int match, Tournament.Team winner, Tournament.Team loser)
        {
            manager.Put("matches/startMatch?fixtureId=" + match).ExpectOk();
            Ball(match, winner, loser, runs: 6).ExpectOk();
            Ball(match, loser, winner, runs: 2).ExpectOk();
            Assert.Equal(winner.Id, (int)manager.Post("scoring/UpdateCricketWinner", match).ExpectOk().Json["winner_id"]);
        }

        private static Answer Ball(int match, Tournament.Team batting, Tournament.Team bowling, int runs = 0, int striker = 0,
            string extras = null, int extraRuns = 0, string wicket = null, int? deliveriesBefore = null)
        {
            return Api.As("mod1").Post("CricketScoring/AddCricketScore", new
            {
                fixture_id = match,
                team_id = batting.Id,
                runs_scored = runs,
                striker_id = batting.Players[striker],
                non_striker_id = batting.Players[striker + 1],
                bowler_id = bowling.Players[0],
                extras,
                extra_runs = extraRuns,
                wicket_type = wicket,
                dismissed_player_id = wicket == null ? (int?)null : batting.Players[striker],
                fielder_id = 0,
                image_Path = "",
                deliveries_before = deliveriesBefore
            });
        }
    }
}
