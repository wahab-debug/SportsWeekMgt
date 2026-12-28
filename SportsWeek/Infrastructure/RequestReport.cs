using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SportsWeek.Infrastructure
{
    /// <summary>Response times and errors, worked out from the lines of the log.</summary>
    public class RequestReport
    {
        private const int ErrorsShown = 20;

        public class Speed
        {
            public string action;
            public int requests;
            public int errors;
            /// <summary>Half of the requests were faster than this (milliseconds).</summary>
            public long p50;
            /// <summary>95 of 100 requests were faster than this (milliseconds).</summary>
            public long p95;
            public long slowest;
        }

        public class Failure
        {
            public DateTime time;
            public string id;
            public string action;
            public string error;
        }

        public Speed total;
        public List<Speed> actions;
        public List<Failure> errors;

        /// <summary>Lines that are not complete, because the server stopped while writing, are skipped.</summary>
        public static RequestReport From(IEnumerable<string> lines, DateTime sinceUtc)
        {
            var requests = new List<KeyValuePair<string, KeyValuePair<long, bool>>>();
            var failures = new List<Failure>();
            foreach (var line in lines)
            {
                var entry = Parse(line);
                if (entry == null) continue;
                var time = (DateTime)entry["time"];
                if (time < sinceUtc) continue;
                var action = (string)entry["action"] ?? "unknown";
                var kind = (string)entry["kind"];
                if (kind == "request" && !action.StartsWith("Monitor/", StringComparison.Ordinal))
                {
                    requests.Add(new KeyValuePair<string, KeyValuePair<long, bool>>(action,
                        new KeyValuePair<long, bool>((long)entry["ms"], (int)entry["status"] >= 500)));
                }
                else if (kind == "error")
                {
                    failures.Add(new Failure { time = time, id = (string)entry["id"], action = action, error = (string)entry["error"] });
                }
            }
            return new RequestReport
            {
                total = Measure("", requests.Select(r => r.Value)),
                actions = requests.GroupBy(r => r.Key, r => r.Value).Select(g => Measure(g.Key, g))
                    .OrderByDescending(s => s.p95).ThenBy(s => s.action).ToList(),
                errors = failures.OrderByDescending(f => f.time).Take(ErrorsShown).ToList()
            };
        }

        /// <summary>The smallest value that is not exceeded by the given share of the values, which must be sorted.</summary>
        public static long Percentile(IList<long> sorted, int percent)
        {
            if (sorted.Count == 0) return 0;
            var rank = (sorted.Count * percent + 99) / 100;
            return sorted[Math.Max(rank, 1) - 1];
        }

        private static Speed Measure(string action, IEnumerable<KeyValuePair<long, bool>> requests)
        {
            var list = requests.ToList();
            var times = list.Select(r => r.Key).OrderBy(ms => ms).ToList();
            return new Speed
            {
                action = action,
                requests = list.Count,
                errors = list.Count(r => r.Value),
                p50 = Percentile(times, 50),
                p95 = Percentile(times, 95),
                slowest = times.LastOrDefault()
            };
        }

        private static JObject Parse(string line)
        {
            try
            {
                var entry = JsonConvert.DeserializeObject<JObject>(line, new JsonSerializerSettings { DateTimeZoneHandling = DateTimeZoneHandling.Utc });
                return entry != null && entry["time"] != null && entry["time"].Type == JTokenType.Date ? entry : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
