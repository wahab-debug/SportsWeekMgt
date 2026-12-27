using System;
using System.Collections.Generic;
using System.Linq;

namespace SportsWeek.Infrastructure
{
    /// <summary>The parts of a delivery needed for statistics.</summary>
    public class Ball
    {
        public int? FixtureId { get; set; }
        public int? TeamId { get; set; }
        public int? StrikerId { get; set; }
        public int? BowlerId { get; set; }
        public int? Runs { get; set; }
        public string Extras { get; set; }
        public int? ExtraRuns { get; set; }
        public string WicketType { get; set; }
    }

    public class BattingLine
    {
        public int PlayerId;
        public int Runs;
        public int BallsFaced;
        public double StrikeRate { get { return BallsFaced == 0 ? 0 : Math.Round(Runs * 100.0 / BallsFaced, 2); } }
    }

    public class BowlingLine
    {
        public int PlayerId;
        public int LegalBalls;
        public int RunsConceded;
        public int Wickets;
        public string Overs { get { return CricketRules.FormatOvers(LegalBalls); } }
        public double Economy { get { return LegalBalls == 0 ? 0 : Math.Round(RunsConceded * 6.0 / LegalBalls, 2); } }
    }

    /// <summary>One place for the scoring rules, so every screen shows the same numbers.</summary>
    public static class CricketRules
    {
        public static readonly string[] ExtraTypes = { "No-Ball", "Wide", "Byes", "Leg Byes", "Penalty Runs" };
        public static readonly string[] WicketTypes = { "Bowled", "Caught", "LBW", "Run Out", "Stumped", "Hit Wicket" };
        private static readonly string[] BowlerWickets = { "Bowled", "Caught", "Caught and Bowled", "LBW", "Stumped", "Hit Wicket" };

        private static bool Is(string value, string expected)
        {
            return string.Equals((value ?? "").Trim(), expected, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsNoBall(string extras) { return Is(extras, "No-Ball"); }
        public static bool IsWide(string extras) { return Is(extras, "Wide"); }

        /// <summary>Wides, no-balls and penalty runs do not use up one of the six balls.</summary>
        public static bool IsLegalBall(string extras)
        {
            return !IsWide(extras) && !IsNoBall(extras) && !Is(extras, "Penalty Runs");
        }

        /// <summary>A no-ball counts as a ball faced; a wide does not.</summary>
        public static bool IsBallFaced(string extras)
        {
            return !IsWide(extras) && !Is(extras, "Penalty Runs");
        }

        /// <summary>Run outs are not credited to the bowler.</summary>
        public static bool IsBowlerWicket(string wicketType)
        {
            return BowlerWickets.Any(w => Is(wicketType, w));
        }

        /// <summary>Runs off the bat, wides and no-balls count against the bowler; byes, leg byes and penalties do not.</summary>
        public static int RunsAgainstBowler(Ball ball)
        {
            var extras = IsWide(ball.Extras) || IsNoBall(ball.Extras) ? ball.ExtraRuns ?? 0 : 0;
            return (ball.Runs ?? 0) + extras;
        }

        public static int TotalRuns(IEnumerable<Ball> balls)
        {
            return balls.Sum(b => (b.Runs ?? 0) + (b.ExtraRuns ?? 0));
        }

        public static string FormatOvers(int legalBalls)
        {
            return legalBalls % 6 == 0 ? (legalBalls / 6).ToString() : legalBalls / 6 + "." + legalBalls % 6;
        }

        /// <summary>Returns the matching official spelling, "" for none, or null when the value is not allowed.</summary>
        public static string Canonical(string value, string[] allowed)
        {
            return string.IsNullOrWhiteSpace(value) ? "" : allowed.FirstOrDefault(a => Is(value, a));
        }

        /// <summary>Only some dismissals are possible off a no-ball or a wide.</summary>
        public static bool IsWicketPossible(string wicketType, string extras)
        {
            if (IsNoBall(extras)) return Is(wicketType, "Run Out");
            if (IsWide(extras)) return Is(wicketType, "Run Out") || Is(wicketType, "Stumped") || Is(wicketType, "Hit Wicket");
            return !Is(extras, "Penalty Runs");
        }

        public static List<BattingLine> Batting(IEnumerable<Ball> balls)
        {
            return balls.Where(b => b.StrikerId != null).GroupBy(b => b.StrikerId.Value)
                .Select(g => new BattingLine
                {
                    PlayerId = g.Key,
                    Runs = g.Sum(b => b.Runs ?? 0),
                    BallsFaced = g.Count(b => IsBallFaced(b.Extras))
                }).ToList();
        }

        public static List<BowlingLine> Bowling(IEnumerable<Ball> balls)
        {
            return balls.Where(b => b.BowlerId != null).GroupBy(b => b.BowlerId.Value)
                .Select(g => new BowlingLine
                {
                    PlayerId = g.Key,
                    LegalBalls = g.Count(b => IsLegalBall(b.Extras)),
                    RunsConceded = g.Sum(b => RunsAgainstBowler(b)),
                    Wickets = g.Count(b => IsBowlerWicket(b.WicketType))
                }).ToList();
        }
    }
}
