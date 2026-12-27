using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web.Http;
using SportsWeek.Infrastructure;

namespace SportsWeek.Controllers
{
    [Authorize(Roles = AdminOnly)]
    public class BackupController : SportsApiController
    {
        //saved copies of the database, newest first
        [HttpGet]
        public HttpResponseMessage list()
        {
            return Success(BackupService.List()
                .Select(f => new { name = f.Name, size = f.Length, created = f.LastWriteTimeUtc }).ToList());
        }

        [HttpPost]
        public HttpResponseMessage create()
        {
            return Success(BackupService.Create());
        }

        [HttpGet]
        public HttpResponseMessage download(string name)
        {
            var path = BackupService.Find(name);
            return path == null
                ? Fail(HttpStatusCode.NotFound, "Backup not found.")
                : Attachment(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), name);
        }

        //all uploaded pictures; they are files on the server, so they are not in the database backup
        [HttpGet]
        public HttpResponseMessage pictures()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".zip");
            BackupService.ZipPictures(path);
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 81920, FileOptions.DeleteOnClose);
            return Attachment(stream, "pictures-" + DateTime.UtcNow.ToString("yyyyMMdd") + ".zip");
        }

        private HttpResponseMessage Attachment(Stream stream, string name)
        {
            var response = Request.CreateResponse(HttpStatusCode.OK);
            response.Content = new StreamContent(stream);
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = name };
            return response;
        }
    }
}
