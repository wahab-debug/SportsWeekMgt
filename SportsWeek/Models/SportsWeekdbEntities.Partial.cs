using System.Data.Entity.Core.EntityClient;
using System.Data.SqlClient;
using SportsWeek.Infrastructure;

namespace SportsWeek.Models
{
    // Kept apart from Model1.Context.cs because that file is regenerated from the .edmx.
    public partial class SportsWeekdbEntities
    {
        private SportsWeekdbEntities(string connectionString) : base(connectionString)
        {
        }

        /// <summary>Uses the SqlConnectionString setting when present, otherwise the one in Web.config.</summary>
        public static SportsWeekdbEntities Create()
        {
            var db = Open();
            // A query that waits longer is stopped, so a locked table cannot hold up all visitors.
            db.Database.CommandTimeout = AppConfig.GetInt("DatabaseTimeoutSeconds", 15);
            return db;
        }

        private static SportsWeekdbEntities Open()
        {
            var sql = AppConfig.SqlConnectionString;
            if (sql == null)
            {
                return new SportsWeekdbEntities();
            }
            var sqlBuilder = new SqlConnectionStringBuilder(sql) { MultipleActiveResultSets = true };
            return new SportsWeekdbEntities(new EntityConnectionStringBuilder
            {
                Metadata = "res://*/Models.Model1.csdl|res://*/Models.Model1.ssdl|res://*/Models.Model1.msl",
                Provider = "System.Data.SqlClient",
                ProviderConnectionString = sqlBuilder.ConnectionString
            }.ConnectionString);
        }
    }
}
