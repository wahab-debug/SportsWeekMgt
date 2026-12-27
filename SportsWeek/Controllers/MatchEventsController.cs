using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class MatchEventsController : SportsApiController
    {
        //add an event of a running match; ImgPath is a picture uploaded before for the same match
        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage AddMatchEvents(Match_Events input, string ImgPath = null)
        {
            if (input == null || input.fixture_id == null || string.IsNullOrWhiteSpace(input.event_type))
            {
                return Fail(HttpStatusCode.BadRequest, "Select the event type.");
            }
            Fixture fixture;
            var error = LoadOpenMatch(input.fixture_id.Value, out fixture);
            if (error != null) return error;
            if (!ArePlayersInMatch(fixture, input.player_id, input.secondary_player_id, input.fielder_id))
            {
                return Fail(HttpStatusCode.BadRequest, "Select players of this match.");
            }

            var matchEvent = new Match_Events
            {
                fixture_id = fixture.id,
                event_time = input.event_time ?? DateTime.Now,
                event_type = input.event_type,
                event_description = input.event_description,
                sessionSport_id = fixture.sessionSport_id,
                player_id = input.player_id,
                secondary_player_id = input.secondary_player_id,
                fielder_id = input.fielder_id
            };
            if (!string.IsNullOrEmpty(ImgPath))
            {
                var image = db.FixturesImages.FirstOrDefault(i => i.image_path == ImgPath && i.fixtures_id == fixture.id);
                if (image == null) return Fail(HttpStatusCode.BadRequest, "Upload the picture first.");
                image.image_time = matchEvent.event_time;
                image.Match_Events = matchEvent;
            }
            db.Match_Events.Add(matchEvent);
            db.SaveChanges();
            return Success("Event added successfully.");
        }

        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage getMatchEvents(int matchId)
        {
            return Success((from e in db.Match_Events
                            join f in db.FixturesImages on e.id equals f.event_id into eventImages
                            from f in eventImages.DefaultIfEmpty()
                            join p1 in db.Players on e.player_id equals p1.id into player1
                            from p1 in player1.DefaultIfEmpty()
                            join p2 in db.Players on e.secondary_player_id equals p2.id into player2
                            from p2 in player2.DefaultIfEmpty()
                            join p3 in db.Players on e.fielder_id equals p3.id into fielder
                            from p3 in fielder.DefaultIfEmpty()
                            where e.fixture_id == matchId
                            orderby e.event_time, e.id
                            select new
                            {
                                event_id = e.id,
                                e.fixture_id,
                                e.event_time,
                                e.event_type,
                                e.event_description,
                                e.sessionSport_id,
                                player_name = p1.Student.name,
                                secondary_player_name = p2.Student.name,
                                fielder_name = p3.Student.name,
                                f.image_path,
                                f.image_time
                            }).ToList());
        }
    }
}
