using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Hosting;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// The only place that writes uploaded files. The file type is decided from the file's
    /// contents, never from a name or type sent by the caller, so only real images are saved.
    /// </summary>
    public static class ImageStore
    {
        public const int MaxBytes = 5 * 1024 * 1024;
        private static readonly Regex DataUri =
            new Regex(@"^data:image/[a-z0-9.+-]+;base64,(?<data>[A-Za-z0-9+/=\s]+)$", RegexOptions.IgnoreCase);

        /// <summary>Returns ".jpg", ".png", ".gif" or ".webp", or null when it is not one of those.</summary>
        public static string DetectExtension(byte[] b)
        {
            if (b == null || b.Length < 12) return null;
            if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
            if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
            if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8') return ".gif";
            if (b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' &&
                b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return ".webp";
            return null;
        }

        /// <summary>Reads a "data:image/...;base64,..." string. Returns null when it is not a valid image.</summary>
        public static byte[] DecodeDataUri(string dataUri, int maxBytes = MaxBytes)
        {
            if (string.IsNullOrEmpty(dataUri) || dataUri.Length > maxBytes / 3L * 4 + 200) return null;
            var match = DataUri.Match(dataUri);
            if (!match.Success) return null;
            try
            {
                var bytes = Convert.FromBase64String(match.Groups["data"].Value);
                return bytes.Length <= maxBytes && DetectExtension(bytes) != null ? bytes : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        /// <summary>Saves an already checked image in the given site folder and returns its new file name.</summary>
        public static string Save(byte[] bytes, string virtualFolder)
        {
            var extension = DetectExtension(bytes);
            if (extension == null) throw new InvalidDataException("Not a supported image.");

            var folder = HostingEnvironment.MapPath(virtualFolder)
                         ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, virtualFolder.TrimStart('~', '/'));
            Directory.CreateDirectory(folder);
            var fileName = Guid.NewGuid() + extension;
            File.WriteAllBytes(Path.Combine(folder, fileName), bytes);
            return fileName;
        }
    }
}
