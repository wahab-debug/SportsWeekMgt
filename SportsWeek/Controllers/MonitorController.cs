using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Infrastructure;

namespace SportsWeek.Controllers
{
    [Authorize(Roles = AdminOnly)]
    public class MonitorController : SportsApiController
    {
        private const int MostHours = 7 * 24;

        //response times and errors of the last hours
        [HttpGet]
        public HttpResponseMessage summary(int hours = 24)
        {
            var now = DateTime.UtcNow;
            var since = now.AddHours(-Math.Max(1, Math.Min(hours, MostHours)));
            var files = new List<string>();
            for (var day = since.Date; day <= now.Date; day = day.AddDays(1))
            {
                if (File.Exists(Log.FileOf(day))) files.Add(Log.FileOf(day));
            }
            var report = RequestReport.From(files.SelectMany(ReadLines), since);
            return Success(new
            {
                report.total,
                report.actions,
                report.errors,
                //a day with very many requests is not logged to its end, so the numbers are not complete
                complete = files.All(f => new FileInfo(f).Length < Log.RequestLimit)
            });
        }

        private static IEnumerable<string> ReadLines(string path)
        {
            //the server may be writing to the file at the same moment
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(file))
            {
                string line;
                while ((line = reader.ReadLine()) != null) yield return line;
            }
        }
    }
}
