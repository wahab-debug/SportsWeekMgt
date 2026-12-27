using System;
using System.Collections.Concurrent;
using System.Linq;

namespace SportsWeek.Infrastructure
{
    /// <summary>Blocks password guessing: 5 wrong passwords lock that account + address for 10 minutes.</summary>
    public static class LoginThrottle
    {
        private const int MaxFailures = 5;
        private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);
        private static readonly ConcurrentDictionary<string, Entry> Failures = new ConcurrentDictionary<string, Entry>();

        private class Entry
        {
            public int Count;
            public DateTime Last;
        }

        public static bool IsBlocked(string key)
        {
            Entry entry;
            return Failures.TryGetValue(key, out entry) &&
                   entry.Count >= MaxFailures &&
                   DateTime.UtcNow - entry.Last < Window;
        }

        public static void Failed(string key)
        {
            var now = DateTime.UtcNow;
            if (Failures.Count > 10000)
            {
                foreach (var old in Failures.Where(f => now - f.Value.Last > Window).ToList())
                {
                    Entry removed;
                    Failures.TryRemove(old.Key, out removed);
                }
            }
            Failures.AddOrUpdate(key,
                k => new Entry { Count = 1, Last = now },
                (k, e) => new Entry { Count = now - e.Last > Window ? 1 : e.Count + 1, Last = now });
        }

        public static void Succeeded(string key)
        {
            Entry removed;
            Failures.TryRemove(key, out removed);
        }
    }
}
