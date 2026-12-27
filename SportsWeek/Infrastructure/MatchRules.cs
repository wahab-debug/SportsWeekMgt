using System;
using System.Collections.Generic;
using System.Linq;

namespace SportsWeek.Infrastructure
{
    /// <summary>Meaning of Fixtures.winner_id: null = not started, 0 = being played, -1 = draw, otherwise the winning team.</summary>
    public static class MatchResult
    {
        public const int InProgress = 0;
        public const int Draw = -1;

        public static bool HasEnded(int? winnerId)
        {
            return winnerId != null && winnerId != InProgress;
        }

        public static bool HasWinner(int? winnerId)
        {
            return winnerId > 0;
        }

        public static int Decide(int? team1Id, int team1Score, int? team2Id, int team2Score)
        {
            if (team1Score == team2Score) return Draw;
            return (team1Score > team2Score ? team1Id : team2Id) ?? Draw;
        }
    }

    /// <summary>Knock-out round names, including the older spellings already stored in the database.</summary>
    public static class Rounds
    {
        public const string Final = "Final";
        public const string SemiFinal = "Semi Final";
        public const string QuarterFinal = "Quarter Final";
        public const string RoundOf16 = "Round of 16";
        public const string RoundOf32 = "Round of 32";

        /// <summary>First round to last.</summary>
        private static readonly string[] Order = { RoundOf32, RoundOf16, QuarterFinal, SemiFinal, Final };

        public static string Normalize(string name)
        {
            var key = (name ?? "").Trim().ToLowerInvariant();
            if (key == "final") return Final;
            if (key.StartsWith("semi")) return SemiFinal;
            if (key.StartsWith("quarter") || key.StartsWith("quater")) return QuarterFinal;
            if (key == "round of 16" || key == "league match 2") return RoundOf16;
            if (key == "round of 32" || key == "league match") return RoundOf32;
            return (name ?? "").Trim();
        }

        public static bool IsKnockout(string name)
        {
            return Order.Contains(Normalize(name));
        }

        public static string Next(string round)
        {
            var i = Array.IndexOf(Order, round);
            return i < 0 || i == Order.Length - 1 ? null : Order[i + 1];
        }

        /// <summary>Rounds that have a following round, latest first.</summary>
        public static IEnumerable<string> FeedersLatestFirst
        {
            get { return Order.Take(Order.Length - 1).Reverse(); }
        }

        /// <summary>Rounds and number of matches for a full bracket, or null when the team count does not fit one.</summary>
        public static List<KeyValuePair<string, int>> Bracket(int teamCount)
        {
            if (!new[] { 4, 8, 16, 32 }.Contains(teamCount)) return null;
            var result = new List<KeyValuePair<string, int>>();
            for (var matches = teamCount / 2; matches >= 1; matches /= 2)
            {
                var stepsFromFinal = (int)Math.Round(Math.Log(matches, 2));
                result.Add(new KeyValuePair<string, int>(Order[Order.Length - 1 - stepsFromFinal], matches));
            }
            return result;
        }
    }
}
