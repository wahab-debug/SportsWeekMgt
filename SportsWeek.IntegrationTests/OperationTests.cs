using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using Xunit;

namespace SportsWeek.IntegrationTests
{
    public class OperationTests
    {
        [Fact]
        public void Public_answers_are_cached_until_something_changes()
        {
            const string sports = "game/getAllgames";
            Api.Visitor.Get(sports).ExpectOk();
            var cached = Api.Visitor.Get(sports).ExpectOk();
            Assert.Equal("HIT", cached.Header("X-Cache"));
            Api.Admin.Post("game/addGame", new { game = "Kabaddi", game_type = "Outdoor", scoring_type = "pointbase" }).ExpectOk();
            var fresh = Api.Visitor.Get(sports).ExpectOk();
            Assert.Null(fresh.Header("X-Cache"));
            Assert.Equal(cached.Json.Count() + 1, fresh.Json.Count());
        }

        [Fact]
        public void Backup_holds_the_data()
        {
            var name = (string)Api.Admin.Post("backup/create").ExpectOk().Json;
            Assert.Equal(name, (string)Api.Admin.Get("backup/list").ExpectOk().Json[0]["name"]);
            var file = Api.Admin.Get("backup/download?name=" + name).ExpectOk();
            using (var zip = new ZipArchive(new MemoryStream(file.Body)))
            using (var reader = new StreamReader(zip.GetEntry("database.sql").Open()))
            {
                var script = reader.ReadToEnd();
                Assert.Contains("INSERT INTO [dbo].[Users]", script);
                Assert.Contains("N'" + Api.RegNo(60) + "'", script);
                Assert.EndsWith("COMMIT;", script.TrimEnd());
            }
            Api.Admin.Get("backup/download?name=../../Web.config").Expect(HttpStatusCode.NotFound);
        }

        [Fact]
        public void Every_request_is_measured()
        {
            var before = Requests("Session/sessionList");
            Assert.Matches("^[0-9a-f]{8}$", Api.Visitor.Get("session/sessionList").ExpectOk().Header("X-Request-Id"));
            Assert.Equal(before + 1, Requests("Session/sessionList"));

            var total = Api.Admin.Get("monitor/summary").ExpectOk().Json["total"];
            Assert.InRange((long)total["p95"], (long)total["p50"], (long)total["slowest"]);
        }

        private static int Requests(string action)
        {
            var entry = Api.Admin.Get("monitor/summary").ExpectOk().Json["actions"].FirstOrDefault(a => (string)a["action"] == action);
            return entry == null ? 0 : (int)entry["requests"];
        }

        [Fact]
        public void Website_is_served_from_the_same_address()
        {
            foreach (var address in new[] { "/", "/login", "/schedules/5" })
            {
                var page = Page(address).ExpectOk();
                Assert.Contains("<app-root>", page.Text);
                Assert.StartsWith("text/html", page.Header("Content-Type"));
            }
            Assert.Equal(HttpStatusCode.NotFound, Page("/missing.js").Status);
            Assert.Equal(HttpStatusCode.NotFound, Page("/api/nothing").Status);
        }

        [Fact]
        public void Private_files_are_never_sent()
        {
            var log = "/App_Data/logs/log-" + DateTime.UtcNow.ToString("yyyyMMdd") + ".jsonl";
            foreach (var address in new[] { "/Web.config", "/bin/SportsWeek.dll", log })
            {
                Assert.Contains(Page(address).Status, new[] { HttpStatusCode.NotFound, HttpStatusCode.Forbidden });
            }
        }

        private static Answer Page(string address)
        {
            return Api.Visitor.Send(new HttpRequestMessage(HttpMethod.Get, address));
        }
    }
}
