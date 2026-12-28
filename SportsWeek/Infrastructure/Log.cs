using System;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Hosting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// Writes one JSON object per line to App_Data/logs, one file per day (UTC). The web server never sends
    /// that folder to visitors. No names, passwords, addresses or request contents are written.
    /// </summary>
    public static class Log
    {
        private const int DaysToKeep = 14;
        // A flood of requests must not fill the disk; errors may use a little more room than requests.
        public const long RequestLimit = 10 * 1024 * 1024;
        private const long ErrorLimit = RequestLimit + 2 * 1024 * 1024;
        private static readonly object Lock = new object();
        private static string currentDay;

        public static string Folder
        {
            get { return Path.Combine(HostingEnvironment.MapPath("~/App_Data") ?? "App_Data", "logs"); }
        }

        public static string FileOf(DateTime day)
        {
            return Path.Combine(Folder, "log-" + day.ToString("yyyyMMdd") + ".jsonl");
        }

        public static void Request(string id, string method, string action, int status, long milliseconds, int userId, bool cached)
        {
            var entry = Entry(status >= 500 ? "error" : "info", "request");
            entry["id"] = id;
            entry["method"] = method;
            entry["action"] = action;
            entry["status"] = status;
            entry["ms"] = milliseconds;
            if (userId > 0) entry["user"] = userId;
            if (cached) entry["cached"] = true;
            Write(entry, RequestLimit);
        }

        public static void Error(string what, Exception exception, string requestId = null)
        {
            var entry = Entry("error", "error");
            if (requestId != null) entry["id"] = requestId;
            entry["action"] = what;
            if (exception != null)
            {
                var cause = CauseOf(exception);
                entry["error"] = cause.GetType().Name + ": " + cause.Message;
                entry["detail"] = exception.ToString();
            }
            Write(entry, ErrorLimit);
        }

        public static void Info(string what)
        {
            var entry = Entry("info", "event");
            entry["action"] = what;
            Write(entry, ErrorLimit);
        }

        /// <summary>The database error when there is one, otherwise the innermost exception; the outer ones only wrap it.</summary>
        private static Exception CauseOf(Exception exception)
        {
            for (var e = exception; e != null; e = e.InnerException)
            {
                if (e is SqlException) return e;
            }
            return exception.GetBaseException();
        }

        private static JObject Entry(string level, string kind)
        {
            return new JObject { { "time", DateTime.UtcNow.ToString("o") }, { "level", level }, { "kind", kind } };
        }

        private static void Write(JObject entry, long limit)
        {
            try
            {
                var line = Encoding.UTF8.GetBytes(entry.ToString(Formatting.None) + "\n");
                lock (Lock)
                {
                    var now = DateTime.UtcNow;
                    var day = now.ToString("yyyyMMdd");
                    if (day != currentDay)
                    {
                        Directory.CreateDirectory(Folder);
                        foreach (var old in Directory.GetFiles(Folder, "log-*.jsonl").OrderByDescending(f => f).Skip(DaysToKeep)) File.Delete(old);
                        currentDay = day;
                    }
                    using (var file = new FileStream(FileOf(now), FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    {
                        if (file.Length < limit) file.Write(line, 0, line.Length);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // A full disk or a missing permission must not stop the website.
                System.Diagnostics.Trace.TraceError("The log could not be written: {0}", ex.Message);
            }
        }
    }
}
