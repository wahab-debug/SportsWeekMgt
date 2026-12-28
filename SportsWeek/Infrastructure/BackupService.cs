using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Hosting;
using SportsWeek.Models;

namespace SportsWeek.Infrastructure
{
    /// <summary>
    /// Saves the whole database once a day as an SQL script in a zip file. The files are in App_Data,
    /// which the web server never sends to visitors; admins download them on the Backups page.
    /// Restore: run Database/schema.sql on an empty database, then the script in the zip file.
    /// </summary>
    public static class BackupService
    {
        private const int FilesToKeep = 14;
        // Reading everything may take longer than a normal query.
        private const int TimeoutSeconds = 120;
        private static readonly TimeSpan Interval = TimeSpan.FromHours(24);
        private static readonly Regex FileName = new Regex(@"^backup-\d{8}-\d{6}\.zip$");
        private static readonly object Lock = new object();
        private static Timer timer;

        private static string Folder
        {
            get { return Path.Combine(HostingEnvironment.MapPath("~/App_Data") ?? "App_Data", "backups"); }
        }

        /// <summary>Checks every hour, because a free host stops the site when nobody uses it.</summary>
        public static void Start()
        {
            timer = new Timer(state => CreateWhenDue(), null, TimeSpan.FromMinutes(1), TimeSpan.FromHours(1));
        }

        public static List<FileInfo> List()
        {
            var folder = new DirectoryInfo(Folder);
            return folder.Exists
                ? folder.GetFiles("backup-*.zip").Where(f => FileName.IsMatch(f.Name)).OrderByDescending(f => f.Name).ToList()
                : new List<FileInfo>();
        }

        /// <summary>Path of a backup, or null when the name is not one of ours.</summary>
        public static string Find(string name)
        {
            return List().Where(f => f.Name == name).Select(f => f.FullName).FirstOrDefault();
        }

        private static void CreateWhenDue()
        {
            try
            {
                var newest = List().FirstOrDefault();
                if (newest == null || DateTime.UtcNow - newest.LastWriteTimeUtc >= Interval) Create();
            }
            catch (Exception ex)
            {
                // An error in a timer would stop the whole site.
                Log.Error("Automatic backup", ex);
            }
        }

        public static string Create()
        {
            lock (Lock)
            {
                Directory.CreateDirectory(Folder);
                var name = "backup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".zip";
                var path = Path.Combine(Folder, name);
                var unfinished = path + ".tmp";
                try
                {
                    using (var zip = ZipFile.Open(unfinished, ZipArchiveMode.Create))
                    using (var writer = new StreamWriter(zip.CreateEntry("database.sql").Open(), new UTF8Encoding(true)))
                    {
                        WriteDatabase(writer);
                    }
                    File.Delete(path);
                    File.Move(unfinished, path);
                }
                finally
                {
                    File.Delete(unfinished);
                }
                foreach (var old in List().Skip(FilesToKeep)) old.Delete();
                Log.Info("Backup created");
                return name;
            }
        }

        private static void WriteDatabase(TextWriter writer)
        {
            using (var db = SportsWeekdbEntities.Create())
            using (var connection = new SqlConnection(db.Database.Connection.ConnectionString))
            {
                connection.Open();
                // Nothing can change between two tables, so the copy is consistent.
                using (var transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                {
                    var tables = Strings(connection, transaction,
                        "SELECT QUOTENAME(s.name) + '.' + QUOTENAME(t.name) FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id " +
                        "WHERE t.is_ms_shipped = 0 AND t.name <> 'sysdiagrams' ORDER BY t.name");
                    writer.WriteLine("-- Backup of SportsWeek, " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm") + " UTC.");
                    writer.WriteLine("-- Restore: run Database/schema.sql on an EMPTY database first, then this script.");
                    writer.WriteLine("SET NOCOUNT ON;\nSET XACT_ABORT ON;\nBEGIN TRANSACTION;");
                    foreach (var table in tables) writer.WriteLine("ALTER TABLE " + table + " NOCHECK CONSTRAINT ALL;");
                    foreach (var table in tables) WriteTable(connection, transaction, table, writer);
                    foreach (var table in tables) writer.WriteLine("ALTER TABLE " + table + " WITH CHECK CHECK CONSTRAINT ALL;");
                    writer.WriteLine("COMMIT;");
                }
            }
        }

        private static void WriteTable(SqlConnection connection, SqlTransaction transaction, string table, TextWriter writer)
        {
            // table is a name read from the database itself and already quoted by it.
            var hasIdentity = Strings(connection, transaction,
                "SELECT name FROM sys.identity_columns WHERE object_id = OBJECT_ID(@table)", table).Any();
            var columns = Strings(connection, transaction,
                "SELECT QUOTENAME(name) FROM sys.columns WHERE object_id = OBJECT_ID(@table) AND is_computed = 0 " +
                "AND TYPE_NAME(system_type_id) <> 'timestamp' ORDER BY column_id", table);
            var columnList = string.Join(", ", columns);

            if (hasIdentity) writer.WriteLine("SET IDENTITY_INSERT " + table + " ON;");
            using (var command = new SqlCommand("SELECT " + columnList + " FROM " + table, connection, transaction) { CommandTimeout = TimeoutSeconds })
            using (var reader = command.ExecuteReader())
            {
                var row = new object[reader.FieldCount];
                while (reader.Read())
                {
                    reader.GetValues(row);
                    writer.WriteLine("INSERT INTO " + table + " (" + columnList + ") VALUES (" +
                                     string.Join(", ", row.Select(SqlScript.Literal)) + ");");
                }
            }
            if (hasIdentity) writer.WriteLine("SET IDENTITY_INSERT " + table + " OFF;");
        }

        private static List<string> Strings(SqlConnection connection, SqlTransaction transaction, string sql, string table = null)
        {
            using (var command = new SqlCommand(sql, connection, transaction) { CommandTimeout = TimeoutSeconds })
            {
                if (table != null) command.Parameters.AddWithValue("@table", table);
                using (var reader = command.ExecuteReader())
                {
                    var result = new List<string>();
                    while (reader.Read()) result.Add(reader.GetString(0));
                    return result;
                }
            }
        }

        /// <summary>Zips the uploaded pictures into the given file.</summary>
        public static void ZipPictures(string target)
        {
            using (var zip = ZipFile.Open(target, ZipArchiveMode.Create))
            {
                foreach (var folder in new[] { "uploads", "Resources/uploads" })
                {
                    var root = new DirectoryInfo(HostingEnvironment.MapPath("~/" + folder));
                    if (!root.Exists) continue;
                    foreach (var file in root.GetFiles("*", SearchOption.AllDirectories))
                    {
                        var inside = file.FullName.Substring(root.FullName.Length).Replace('\\', '/').TrimStart('/');
                        // Pictures are compressed already.
                        zip.CreateEntryFromFile(file.FullName, folder + "/" + inside, CompressionLevel.NoCompression);
                    }
                }
            }
        }
    }
}
