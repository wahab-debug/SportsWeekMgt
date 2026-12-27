using System;
using System.Globalization;
using System.Text;

namespace SportsWeek.Infrastructure
{
    /// <summary>Writes values as T-SQL text for the backup file.</summary>
    public static class SqlScript
    {
        public static string Name(string name)
        {
            return "[" + name.Replace("]", "]]") + "]";
        }

        public static string Literal(object value)
        {
            if (value == null || value is DBNull) return "NULL";
            if (value is bool) return (bool)value ? "1" : "0";
            if (value is byte[]) return "0x" + BitConverter.ToString((byte[])value).Replace("-", "");
            // This form is read the same way under every language setting of the server.
            if (value is DateTime) return "'" + ((DateTime)value).ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture) + "'";
            if (value is TimeSpan) return "'" + ((TimeSpan)value).ToString("c", CultureInfo.InvariantCulture) + "'";
            if (value is double) return ((double)value).ToString("R", CultureInfo.InvariantCulture);
            if (value is float) return ((float)value).ToString("R", CultureInfo.InvariantCulture);
            if (value is string || value is Guid || value is char) return Text(value.ToString());
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Line breaks and "$(" are written in pieces: a line that says GO, or a $(name), inside a text
        /// would otherwise be taken as a command by the SQL tools.
        /// </summary>
        private static string Text(string value)
        {
            var text = value.Replace("'", "''");
            if (text.IndexOfAny(new[] { '\r', '\n' }) < 0 && !text.Contains("$(")) return "N'" + text + "'";
            return new StringBuilder("CAST(N'' AS nvarchar(max))+N'").Append(text)
                .Replace("\r", "'+NCHAR(13)+N'").Replace("\n", "'+NCHAR(10)+N'").Replace("$(", "$'+N'(")
                .Append("'").ToString();
        }
    }
}
