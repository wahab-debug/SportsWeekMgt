using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

// The tests share one server and one database.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace SportsWeek.IntegrationTests
{
    public class Answer
    {
        public HttpStatusCode Status;
        public HttpResponseMessage Response;
        public byte[] Body;

        public string Text { get { return Encoding.UTF8.GetString(Body); } }
        public JToken Json { get { return JToken.Parse(Text); } }

        public Answer Expect(HttpStatusCode status)
        {
            Assert.True(status == Status, $"Expected {(int)status} but got {(int)Status} for {Response.RequestMessage.RequestUri}: {Text}");
            return this;
        }

        public Answer ExpectOk()
        {
            return Expect(HttpStatusCode.OK);
        }

        public string Header(string name)
        {
            IEnumerable<string> values;
            return Response.Headers.TryGetValues(name, out values) || Response.Content.Headers.TryGetValues(name, out values)
                ? string.Join(",", values) : null;
        }
    }

    /// <summary>Sends requests as one user, or as a visitor.</summary>
    public class Api
    {
        public const string Password = "test-password";
        private static readonly Uri Server = new Uri(Environment.GetEnvironmentVariable("SPORTSWEEK_TEST_URL") ?? "http://localhost:8099");
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
        {
            BaseAddress = Server,
            Timeout = TimeSpan.FromSeconds(100)
        };
        private static readonly Dictionary<string, Api> LoggedIn = new Dictionary<string, Api>();

        public static readonly Api Visitor = new Api();
        public string Cookie { get; private set; }

        public static Api Admin { get { return As("admin"); } }

        /// <summary>Student 1 to 10 have an account.</summary>
        public static Api Student(int number)
        {
            return As(RegNo(number));
        }

        public static string RegNo(int number)
        {
            return "2021-Arid-" + number.ToString("0000");
        }

        public static Api As(string registrationNo)
        {
            Api api;
            if (!LoggedIn.TryGetValue(registrationNo, out api))
            {
                var setCookie = Login(registrationNo, Password).ExpectOk().Header("Set-Cookie");
                LoggedIn[registrationNo] = api = new Api { Cookie = setCookie.Split(';')[0] };
            }
            return api;
        }

        public static Answer Login(string registrationNo, string password)
        {
            return Visitor.Post("user/login", new { registration_no = registrationNo, password });
        }

        public Answer Get(string path)
        {
            return Send(new HttpRequestMessage(HttpMethod.Get, "/api/" + path));
        }

        public Answer Post(string path, object body = null)
        {
            return Send(new HttpRequestMessage(HttpMethod.Post, "/api/" + path) { Content = JsonBody(body) });
        }

        public Answer Put(string path, object body = null)
        {
            return Send(new HttpRequestMessage(HttpMethod.Put, "/api/" + path) { Content = JsonBody(body) });
        }

        public Answer Upload(string path, string fileName, byte[] file)
        {
            var part = new ByteArrayContent(file);
            part.Headers.TryAddWithoutValidation("Content-Type", "image/png");
            var form = new MultipartFormDataContent();
            form.Add(part, "file", fileName);
            return Send(new HttpRequestMessage(HttpMethod.Post, "/api/" + path) { Content = form });
        }

        public Answer Send(HttpRequestMessage request, bool withHeader = true)
        {
            if (Cookie != null) request.Headers.Add("Cookie", Cookie);
            if (withHeader) request.Headers.Add("X-Requested-With", "test");
            var response = Http.SendAsync(request).GetAwaiter().GetResult();
            return new Answer
            {
                Status = response.StatusCode,
                Response = response,
                Body = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
            };
        }

        private static HttpContent JsonBody(object body)
        {
            return new StringContent(body == null ? "" : JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
        }
    }
}
