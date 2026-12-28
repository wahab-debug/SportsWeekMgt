using System.Linq;
using System.Net;
using System.Net.Http;
using Xunit;

namespace SportsWeek.IntegrationTests
{
    public class AccountTests
    {
        [Fact]
        public void Login_is_kept_in_a_cookie_that_scripts_cannot_read()
        {
            var answer = Api.Login("admin", Api.Password).ExpectOk();
            var cookie = answer.Header("Set-Cookie");
            Assert.Contains("HttpOnly", cookie);
            Assert.Contains("SameSite=Strict", cookie);
            Assert.Equal("Admin", (string)answer.Json["role"]);
            Assert.DoesNotContain("token", answer.Text);
            Assert.DoesNotContain("password", answer.Text);
        }

        [Fact]
        public void Wrong_passwords_are_refused_and_then_blocked()
        {
            for (var i = 0; i < 5; i++) Api.Login("nobody", "wrong").Expect(HttpStatusCode.Unauthorized);
            Api.Login("nobody", "wrong").Expect((HttpStatusCode)429);
        }

        [Fact]
        public void Registration_never_gives_a_role()
        {
            var account = new { name = "New", registration_no = "2021-Arid-0900", password = "long-enough", role = "Admin" };
            Api.Visitor.Post("user/postuser", account).ExpectOk();
            Assert.Equal("User", (string)Api.Admin.Get("user/getById/2021-Arid-0900").ExpectOk().Json["role"]);
            Api.Visitor.Post("user/postuser", account).Expect(HttpStatusCode.Conflict);
            Api.Visitor.Post("user/postuser", new { name = "New", registration_no = "2021-Arid-0901", password = "short" }).Expect(HttpStatusCode.BadRequest);
        }

        [Theory]
        [InlineData("GET", "user/userlist")]
        [InlineData("GET", "backup/list")]
        [InlineData("GET", "monitor/summary")]
        [InlineData("POST", "backup/create")]
        [InlineData("POST", "session/sessionAdd")]
        [InlineData("POST", "team/ApproveTeamById")]
        [InlineData("PUT", "matches/startMatch?fixtureId=1")]
        [InlineData("DELETE", "user/deleteUser/mod1")]
        public void Staff_actions_are_closed_to_visitors_and_students(string method, string path)
        {
            foreach (var caller in new[] { Api.Visitor, Api.Student(1) })
            {
                var request = new HttpRequestMessage(new HttpMethod(method), "/api/" + path);
                if (method != "GET") request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
                caller.Send(request).Expect(HttpStatusCode.Unauthorized);
            }
        }

        [Fact]
        public void Another_website_cannot_make_changes_in_a_visitors_name()
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/session/sessionAdd") { Content = new StringContent("x") };
            Api.Admin.Send(request, withHeader: false).Expect(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public void Students_see_only_their_own_account()
        {
            Api.Student(1).Get("user/getById/" + Api.RegNo(1)).ExpectOk();
            Api.Student(1).Get("user/getById/admin").Expect(HttpStatusCode.Forbidden);
        }

        [Fact]
        public void User_list_is_searched_and_paged_by_the_server()
        {
            var page = Api.Admin.Get("user/userlist?search=2021-arid-000&pageSize=4&page=2").ExpectOk().Json;
            Assert.Equal(9, (int)page["total"]);
            Assert.Equal(4, page["items"].Count());
            Assert.Equal(0, (int)Api.Admin.Get("user/userlist?search=' OR 1=1 --").ExpectOk().Json["total"]);
        }
    }
}
