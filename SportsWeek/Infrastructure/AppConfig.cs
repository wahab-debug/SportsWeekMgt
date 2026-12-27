using System;
using System.Configuration;
using System.Linq;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// Settings that differ between machines, or must stay out of git.
    /// Looked up as an environment variable first, then in Web.config / Secrets.config.
    /// </summary>
    public static class AppConfig
    {
        public static string Get(string key)
        {
            var value = Environment.GetEnvironmentVariable("SPORTSWEEK_" + key);
            if (string.IsNullOrWhiteSpace(value))
            {
                value = ConfigurationManager.AppSettings[key];
            }
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        public static int GetInt(string key, int fallback)
        {
            int value;
            return int.TryParse(Get(key), out value) && value > 0 ? value : fallback;
        }

        /// <summary>Plain SQL Server connection string (no Entity Framework metadata).</summary>
        public static string SqlConnectionString
        {
            get { return Get("SqlConnectionString"); }
        }

        public static string JwtSecret
        {
            get { return Get("JwtSecret"); }
        }

        /// <summary>Websites allowed to call the API from a browser, comma separated.</summary>
        public static string AllowedOrigins
        {
            get
            {
                var origins = (Get("AllowedOrigins") ?? "http://localhost:4200")
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(o => o.Trim().TrimEnd('/'))
                    .Where(o => o.Length > 0);
                return string.Join(",", origins);
            }
        }
    }
}
