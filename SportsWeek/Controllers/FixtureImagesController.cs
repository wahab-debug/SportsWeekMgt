using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web;
using System.Web.Http;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class FixtureImagesController : SportsApiController
    {
        private const string Folder = "~/Resources/uploads/fixtures";
        private const string StoredUrl = "/uploads/fixtures/";

        [HttpPost, Authorize(Roles = Staff)]
        public HttpResponseMessage UploadImage(int fixturesId)
        {
            var fixture = db.Fixtures.FirstOrDefault(f => f.id == fixturesId);
            if (fixture == null) return Fail(HttpStatusCode.NotFound, "Match not found.");
            if (!CanManage(fixture.sessionSport_id)) return Fail(HttpStatusCode.Forbidden, "You do not manage this match.");

            // Read and check every file first, so either all of them are saved or none.
            var files = HttpContext.Current.Request.Files;
            var images = new List<byte[]>();
            for (var i = 0; i < files.Count; i++)
            {
                if (files[i].ContentLength > ImageStore.MaxBytes) images.Add(null);
                else
                {
                    var bytes = new byte[files[i].ContentLength];
                    using (var buffer = new MemoryStream(bytes)) files[i].InputStream.CopyTo(buffer);
                    images.Add(bytes);
                }
            }
            if (images.Count == 0 || images.Any(b => ImageStore.DetectExtension(b) == null))
            {
                return Fail(HttpStatusCode.BadRequest, "Choose JPG, PNG, GIF or WebP images of 5 MB at most.");
            }

            var paths = images.Select(b => StoredUrl + ImageStore.Save(b, Folder)).ToList();
            foreach (var path in paths)
            {
                db.FixturesImages.Add(new FixturesImage { fixtures_id = fixturesId, image_path = path });
            }
            db.SaveChanges();
            return Success(paths);
        }

        //web paths of all pictures of a match (an empty list when there are none)
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage GetImages(int fixturesId)
        {
            var stored = db.FixturesImages.Where(f => f.fixtures_id == fixturesId && f.image_path != null && f.image_path != "")
                .OrderBy(f => f.id).Select(f => f.image_path).ToList();
            return Success(stored.Select(p => "Resources" + StoredUrl + p.Split('/', '\\').Last()).ToList());
        }
    }
}
