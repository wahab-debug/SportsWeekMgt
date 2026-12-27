using System.Collections.Generic;
using System.Linq;
using SportsWeek.Models;

namespace SportsWeek.Infrastructure
{
    /// <summary>Loads deliveries and builds the cricket tables shown on the site.</summary>
    public class CricketStats
    {
        private readonly SportsWeekdbEntities db;

        public CricketStats(SportsWeekdbEntities db)
        {
            this.db = db;
        }

        private static List<Ball> Load(IQueryable<delivery> deliveries)
        {
            return deliveries.Select(d => new Ball
            {
                FixtureId = d.fixture_id,
                TeamId = d.team_id,
                StrikerId = d.striker_id,
                BowlerId = d.bowler_id,
                Runs = d.runs_scored,
                Extras = d.extras,
                ExtraRuns = d.extra_runs,
                WicketType = d.wicket_type
            }).ToList();
        }

        public List<Ball> ForFixture(int fixtureId)
        {
            return Load(db.deliveries.Where(d => d.fixture_id == fixtureId));
        }

        public List<Ball> ForSession(int sessionId)
        {
            return Load(db.deliveries.Where(d => d.Fixture.SessionSport.session_id == sessionId));
        }

        public List<Ball> ForPlayers(List<int> playerIds, int? sessionId)
        {
            return Load(db.deliveries.Where(d =>
                (sessionId == null || d.Fixture.SessionSport.session_id == sessionId) &&
                (playerIds.Contains(d.striker_id ?? 0) || playerIds.Contains(d.bowler_id ?? 0))));
        }

        public Dictionary<int, string> PlayerNames(IEnumerable<int> playerIds)
        {
            var ids = playerIds.Distinct().ToList();
            return db.Players.Where(p => ids.Contains(p.id))
                .Select(p => new { p.id, p.Student.name }).ToList()
                .ToDictionary(p => p.id, p => p.name ?? "Unknown");
        }

        public static string NameOf(Dictionary<int, string> names, int? playerId, string missing = "Unknown")
        {
            string name;
            return playerId != null && names.TryGetValue(playerId.Value, out name) ? name : missing;
        }

        public List<object> TopScorers(List<Ball> balls)
        {
            var top = CricketRules.Batting(balls)
                .OrderByDescending(b => b.Runs).ThenByDescending(b => b.StrikeRate).Take(3).ToList();
            var names = PlayerNames(top.Select(b => b.PlayerId));
            return top.Select(b => (object)new
            {
                batsmanId = b.PlayerId,
                batsmanName = NameOf(names, b.PlayerId),
                totalRuns = b.Runs,
                ballsFaced = b.BallsFaced,
                strikeRate = b.StrikeRate,
                oversPlayed = CricketRules.FormatOvers(b.BallsFaced)
            }).ToList();
        }

        public List<object> TopWicketTakers(List<Ball> balls)
        {
            var top = CricketRules.Bowling(balls).Where(b => b.Wickets > 0)
                .OrderByDescending(b => b.Wickets).ThenBy(b => b.Economy).Take(3).ToList();
            var names = PlayerNames(top.Select(b => b.PlayerId));
            return top.Select(b => (object)new
            {
                bowlerId = b.PlayerId,
                bowlerName = NameOf(names, b.PlayerId),
                wickets = b.Wickets,
                oversFormatted = b.Overs,
                runsConceded = b.RunsConceded,
                economyRate = b.Economy
            }).ToList();
        }

        public List<object> BestPlayers(List<Ball> balls)
        {
            var batting = CricketRules.Batting(balls).ToDictionary(b => b.PlayerId);
            var bowling = CricketRules.Bowling(balls).ToDictionary(b => b.PlayerId);
            var top = batting.Keys.Union(bowling.Keys).Select(id =>
            {
                BattingLine bat;
                BowlingLine bowl;
                batting.TryGetValue(id, out bat);
                bowling.TryGetValue(id, out bowl);
                return new { id, bat = bat ?? new BattingLine(), bowl = bowl ?? new BowlingLine() };
            }).OrderByDescending(p => p.bat.Runs * 2 + p.bowl.Wickets * 25).Take(3).ToList();

            var names = PlayerNames(top.Select(p => p.id));
            return top.Select(p => (object)new
            {
                PlayerId = p.id,
                PlayerName = NameOf(names, p.id),
                BattingRuns = p.bat.Runs,
                BattingStrikeRate = p.bat.StrikeRate,
                WicketsTaken = p.bowl.Wickets,
                BowlingEconomy = p.bowl.Economy,
                MatchesPlayed = balls.Where(b => b.StrikerId == p.id || b.BowlerId == p.id)
                                     .Select(b => b.FixtureId).Distinct().Count()
            }).ToList();
        }
    }
}
