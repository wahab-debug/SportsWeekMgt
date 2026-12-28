using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace SportsWeek.IntegrationTests
{
    /// <summary>Shared by all tests that need sports: offers both in the session of the seed data.</summary>
    public class Tournament
    {
        public static readonly byte[] Png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        public static readonly string PngUrl = "data:image/png;base64," + Convert.ToBase64String(Png);

        public class Sport
        {
            public int Id;
            /// <summary>Id of the sport in this session.</summary>
            public int OfferId;
            public Api Manager;
        }

        public class Team
        {
            public int Id;
            public int[] Players;
        }

        public readonly Sport Cricket;
        public readonly Sport Football;

        public Tournament()
        {
            Cricket = Offer("Cricket", "mod1");
            Football = Offer("Football", "mod2");
        }

        private static Sport Offer(string game, string manager)
        {
            var id = (int)Api.Visitor.Get("game/getAllgames").ExpectOk().Json.First(g => (string)g["game"] == game)["id"];
            var managerId = (int)Api.Admin.Get("user/getById/" + manager).ExpectOk().Json["id"];
            Api.Admin.Post("game/gameAddToLatestSession", new { sports_id = id, managed_by = managerId, no_of_teams = 4 }).ExpectOk();
            var offers = Api.Visitor.Get("game/gameBySession").ExpectOk().Json;
            return new Sport { Id = id, OfferId = (int)offers.First(g => (string)g["game"] == game)["sessionsportid"], Manager = Api.As(manager) };
        }

        /// <summary>A student enrols a team with twelve players and the manager approves it.</summary>
        public Team Enrol(Sport sport, string name, int captain, int firstPlayer)
        {
            var id = (int)Api.Student(captain).Post("team/postTeam", new
            {
                Tname = name, className = "BSCS8", sport_id = sport.Id, Image_path = PngUrl, teamStatus = 1, TeamType = "MultiUser"
            }).ExpectOk().Json["teamid"];
            Assert.Equal(0, (int)sport.Manager.Get("team/AllTeamsByEM").ExpectOk().Json.First(t => (int)t["teamid"] == id)["status"]);

            Api.Student(captain).Post("player/addPlayer?teamId=" + id, Enumerable.Range(firstPlayer, 12).Select(Api.RegNo)).ExpectOk();
            sport.Manager.Post("team/ApproveTeamById", id).ExpectOk();
            var players = sport.Manager.Get("player/getTeamPlayers?teamId=" + id).ExpectOk().Json.Select(p => (int)p["playerId"]).ToArray();
            Assert.Equal(12, players.Length);
            return new Team { Id = id, Players = players };
        }

        public List<JToken> Matches(Sport sport)
        {
            return Api.Visitor.Get("matches/getMatchesbySessionSport?sessionSportID=" + sport.OfferId).ExpectOk().Json.ToList();
        }
    }
}
