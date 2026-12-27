using System.Linq;
using SportsWeek.Infrastructure;
using Xunit;

namespace SportsWeek.Tests
{
    public class RulesTests
    {
        private static Ball Ball(int runs = 0, string extras = null, int extraRuns = 0, string wicket = null)
        {
            return new Ball { FixtureId = 1, TeamId = 1, StrikerId = 10, BowlerId = 20, Runs = runs, Extras = extras, ExtraRuns = extraRuns, WicketType = wicket };
        }

        [Fact]
        public void Bowling_counts_wides_and_no_balls_but_not_byes()
        {
            var line = CricketRules.Bowling(new[]
            {
                Ball(4), Ball(0, "Wide", 3), Ball(6, "No-Ball", 1), Ball(0, "Byes", 2), Ball(0, "Leg Byes", 1), Ball(0, "Penalty Runs", 5), Ball(0, null, 0, "LBW")
            }).Single();
            Assert.Equal(14, line.RunsConceded);
            Assert.Equal(4, line.LegalBalls);
            Assert.Equal("0.4", line.Overs);
            Assert.Equal(1, line.Wickets);
        }

        [Fact]
        public void Batting_counts_no_ball_runs_and_ignores_wides()
        {
            var line = CricketRules.Batting(new[] { Ball(4), Ball(6, "No-Ball", 1), Ball(0, "Wide", 1) }).Single();
            Assert.Equal(10, line.Runs);
            Assert.Equal(2, line.BallsFaced);
            Assert.Equal(500, line.StrikeRate);
        }

        [Theory]
        [InlineData("Bowled", true)]
        [InlineData("lbw", true)]
        [InlineData("hit wicket", true)]
        [InlineData("Run Out", false)]
        [InlineData(null, false)]
        public void Bowler_gets_credit_except_for_run_outs(string wicket, bool expected)
        {
            Assert.Equal(expected, CricketRules.IsBowlerWicket(wicket));
        }

        [Theory]
        [InlineData("Bowled", "No-Ball", false)]
        [InlineData("Run Out", "No-Ball", true)]
        [InlineData("Caught", "Wide", false)]
        [InlineData("Stumped", "Wide", true)]
        [InlineData("Bowled", "", true)]
        public void Only_some_wickets_are_possible_off_extras(string wicket, string extras, bool expected)
        {
            Assert.Equal(expected, CricketRules.IsWicketPossible(wicket, extras));
        }

        [Fact]
        public void Six_legal_balls_make_an_over()
        {
            Assert.Equal("1", CricketRules.FormatOvers(6));
            Assert.Equal("1.1", CricketRules.FormatOvers(7));
        }

        [Fact]
        public void Match_result_knows_draws_and_running_matches()
        {
            Assert.Equal(7, MatchResult.Decide(7, 2, 8, 1));
            Assert.Equal(8, MatchResult.Decide(7, 1, 8, 2));
            Assert.Equal(MatchResult.Draw, MatchResult.Decide(7, 1, 8, 1));
            Assert.False(MatchResult.HasEnded(null));
            Assert.False(MatchResult.HasEnded(MatchResult.InProgress));
            Assert.True(MatchResult.HasEnded(MatchResult.Draw));
            Assert.False(MatchResult.HasWinner(MatchResult.Draw));
        }

        [Theory]
        [InlineData("final", "Final")]
        [InlineData("semi", "Semi Final")]
        [InlineData("Quater-1", "Quarter Final")]
        [InlineData("League Match", "Round of 32")]
        [InlineData("League Match 2", "Round of 16")]
        [InlineData("league", "league")]
        public void Old_round_names_are_understood(string stored, string expected)
        {
            Assert.Equal(expected, Rounds.Normalize(stored));
        }

        [Theory]
        [InlineData(4, "Semi Final", 3)]
        [InlineData(8, "Quarter Final", 7)]
        [InlineData(16, "Round of 16", 15)]
        [InlineData(32, "Round of 32", 31)]
        public void Bracket_has_all_rounds(int teams, string firstRound, int matches)
        {
            var bracket = Rounds.Bracket(teams);
            Assert.Equal(firstRound, bracket[0].Key);
            Assert.Equal(Rounds.Final, bracket.Last().Key);
            Assert.Equal(matches, bracket.Sum(r => r.Value));
            Assert.Null(Rounds.Bracket(teams + 1));
        }
    }
}
