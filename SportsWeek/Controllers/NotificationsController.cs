using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    /// <summary>Matches a user follows. Everything here is about the logged-in user only.</summary>
    public class NotificationsController : SportsApiController
    {
        private Notification Find(int fixtureId)
        {
            var userId = CurrentUserId;
            return db.Notifications.FirstOrDefault(n => n.user_id == userId && n.fixture_id == fixtureId);
        }

        //follow a match
        [HttpPost]
        public HttpResponseMessage addNotification(Notification input)
        {
            if (input == null || input.fixture_id == null || !db.Fixtures.Any(f => f.id == input.fixture_id))
            {
                return Fail(HttpStatusCode.NotFound, "Match not found.");
            }
            var existing = Find(input.fixture_id.Value);
            if (existing == null)
            {
                existing = db.Notifications.Add(new Notification { user_id = CurrentUserId, fixture_id = input.fixture_id });
            }
            existing.isRead = 0;
            db.SaveChanges();
            return Success("You now follow this match.");
        }

        //stop following a match
        [HttpDelete]
        public HttpResponseMessage removeNotification(int fixtureId)
        {
            var existing = Find(fixtureId);
            if (existing != null)
            {
                db.Notifications.Remove(existing);
                db.SaveChanges();
            }
            return Success("You no longer follow this match.");
        }

        [HttpPut]
        public HttpResponseMessage markAsRead(int fixtureId)
        {
            var existing = Find(fixtureId);
            if (existing == null) return Fail(HttpStatusCode.NotFound, "Notification not found.");
            existing.isRead = 1;
            db.SaveChanges();
            return Request.CreateResponse(HttpStatusCode.OK);
        }

        [HttpGet]
        public HttpResponseMessage fetchNotifications()
        {
            var userId = CurrentUserId;
            var rows = db.Notifications.Where(n => n.user_id == userId && n.Fixture != null)
                .OrderBy(n => n.isRead).ThenByDescending(n => n.Fixture.matchDate)
                .Select(n => new
                {
                    n.id,
                    n.isRead,
                    FixtureId = n.Fixture.id,
                    n.Fixture.team1_id,
                    n.Fixture.team2_id,
                    team1 = n.Fixture.Team.Tname,
                    team2 = n.Fixture.Team1.Tname,
                    n.Fixture.match_type,
                    n.Fixture.matchDate,
                    n.Fixture.winner_id
                }).ToList();
            return Success(rows.Select(n => new
            {
                NotificationId = n.id,
                n.FixtureId,
                IsRead = n.isRead,
                Team1Name = n.team1 ?? "Yet to Decide",
                Team1Id = n.team1_id ?? 0,
                Team2Name = n.team2 ?? "Yet to Decide",
                Team2Id = n.team2_id ?? 0,
                MatchType = n.match_type,
                MatchDate = n.matchDate,
                WinnerTeam = n.winner_id == MatchResult.Draw ? "Draw"
                    : !MatchResult.HasWinner(n.winner_id) ? "No winner yet"
                    : n.winner_id == n.team1_id ? n.team1 : n.team2,
                WinnerId = MatchResult.HasWinner(n.winner_id) ? n.winner_id : 0
            }).ToList());
        }
    }
}
