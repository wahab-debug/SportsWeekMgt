using System;
using System.Linq;
using SportsWeek.Infrastructure;
using Xunit;

namespace SportsWeek.Tests
{
    public class RequestReportTests
    {
        private static readonly DateTime Now = new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);

        private static string Request(string action, int milliseconds, int status = 200, int minutesAgo = 1)
        {
            return "{\"time\":\"" + Now.AddMinutes(-minutesAgo).ToString("o") + "\",\"level\":\"info\",\"kind\":\"request\",\"action\":\"" +
                   action + "\",\"status\":" + status + ",\"ms\":" + milliseconds + "}";
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(10, 10)]
        [InlineData(20, 19)]
        [InlineData(100, 95)]
        [InlineData(101, 96)]
        public void Percentile_is_not_exceeded_by_95_of_100(int count, long expected)
        {
            Assert.Equal(expected, RequestReport.Percentile(Enumerable.Range(1, count).Select(i => (long)i).ToList(), 95));
        }

        [Fact]
        public void Report_measures_each_action_and_puts_the_slowest_first()
        {
            var lines = Enumerable.Range(1, 100).Select(i => Request("Game/fast", i))
                .Concat(new[] { Request("Game/slow", 900), Request("Game/slow", 700, 500), Request("Monitor/summary", 5000), Request("Game/fast", 9999, 200, 61) });
            var report = RequestReport.From(lines, Now.AddHours(-1));

            Assert.Equal(102, report.total.requests);
            Assert.Equal(1, report.total.errors);
            Assert.Equal(97, report.total.p95);
            Assert.Equal(900, report.total.slowest);
            Assert.Equal(new[] { "Game/slow", "Game/fast" }, report.actions.Select(a => a.action));
            Assert.Equal(new long[] { 700, 900, 900 }, new[] { report.actions[0].p50, report.actions[0].p95, report.actions[0].slowest });
            Assert.Equal(95, report.actions[1].p95);
        }

        [Fact]
        public void Report_lists_errors_and_skips_broken_lines()
        {
            var error = "{\"time\":\"" + Now.ToString("o") + "\",\"kind\":\"error\",\"id\":\"1a2b3c4d\",\"action\":\"Team/x\",\"error\":\"SqlException: gone\"}";
            var report = RequestReport.From(new[] { "", "{\"time\":\"2027-01-01T1", "[]", "{}", "{\"time\":\"yesterday\"}", error }, Now.AddHours(-1));

            Assert.Equal(0, report.total.requests);
            Assert.Equal(0, report.total.p95);
            Assert.Equal("1a2b3c4d", report.errors.Single().id);
            Assert.Equal("SqlException: gone", report.errors.Single().error);
        }
    }
}
