using System;
using System.Collections.Concurrent;
using System.Linq;

namespace SportsWeek.Infrastructure
{
    /// <summary>Counts requests per key in windows of one minute.</summary>
    public class RateLimiter
    {
        private const int MaxKeys = 10000;
        private readonly ConcurrentDictionary<string, Window> windows = new ConcurrentDictionary<string, Window>();
        private readonly int limit;

        private class Window
        {
            public long Minute;
            public int Count;
        }

        public RateLimiter(int limitPerMinute)
        {
            limit = limitPerMinute;
        }

        public bool Allow(string key, DateTime utcNow)
        {
            var minute = utcNow.Ticks / TimeSpan.TicksPerMinute;
            if (windows.Count > MaxKeys)
            {
                foreach (var old in windows.Where(w => w.Value.Minute != minute).ToList())
                {
                    Window removed;
                    windows.TryRemove(old.Key, out removed);
                }
            }
            var window = windows.AddOrUpdate(key,
                k => new Window { Minute = minute, Count = 1 },
                (k, w) => new Window { Minute = minute, Count = w.Minute == minute ? w.Count + 1 : 1 });
            return window.Count <= limit;
        }
    }
}
