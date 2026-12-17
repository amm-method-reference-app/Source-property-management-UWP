using System;
using System.IO;
using Microsoft.Data.Sqlite;

namespace PropertyInsurance.Core.Data
{
    /// <summary>
    /// Owns the SQLite file. Each operation opens its own connection (SQLite connections are cheap and this
    /// avoids sharing one connection across async UI calls). Foreign keys are enforced per connection.
    /// </summary>
    public sealed class Database
    {
        public const string DemoMarker = "PROPERTY-INSURANCE-DEMO-DB";

        private readonly string _filePath;
        private readonly string _connectionString;

        public Database(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Database path is required.");
            _filePath = filePath;
            _connectionString = "Data Source=" + filePath;
        }

        public string FilePath { get { return _filePath; } }

        public SqliteConnection Open()
        {
            var connection = new SqliteConnection(_connectionString);
            try
            {
                connection.Open();
                using (var pragma = connection.CreateCommand())
                {
                    pragma.CommandText = "PRAGMA foreign_keys = ON;";
                    pragma.ExecuteNonQuery();
                }
                return connection;
            }
            catch (SqliteException ex)
            {
                connection.Dispose();
                throw new DatabaseUnavailableException("Cannot open the demo database file. " + ex.Message, ex);
            }
        }

        /// <summary>Creates schema objects if missing. Idempotent. Records the demo marker on first creation.</summary>
        public void Initialize()
        {
            using (var connection = Open())
            using (var tx = connection.BeginTransaction())
            {
                // Refuse to add objects to a file that holds tables this application did not create.
                long userTables = CountTables(connection, tx);
                long ownMeta = CountTableNamed(connection, tx, "app_meta");
                if (userTables > 0 && ownMeta == 0)
                {
                    throw new InvalidOperationException("Refusing to initialize: the file contains tables this application did not create.");
                }

                foreach (string statement in Schema.Statements)
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = statement;
                        cmd.ExecuteNonQuery();
                    }
                }
                using (var cmd = connection.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "INSERT OR IGNORE INTO app_meta (key, value) VALUES ('demo_marker', @marker);";
                    cmd.Parameters.AddWithValue("@marker", DemoMarker);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        /// <summary>True when the file exists, is local, and carries the exact demo marker. Used by seed and reset tools.</summary>
        public bool IsLabeledDemoDatabase()
        {
            if (_filePath.StartsWith(@"\\", StringComparison.Ordinal)) return false; // UNC/network paths are refused
            if (!File.Exists(_filePath)) return false;
            try
            {
                using (var connection = Open())
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT value FROM app_meta WHERE key = 'demo_marker';";
                    object value = cmd.ExecuteScalar();
                    return value != null && string.Equals(value.ToString(), DemoMarker, StringComparison.Ordinal);
                }
            }
            catch (SqliteException)
            {
                return false; // not a database this application created
            }
            catch (DatabaseUnavailableException)
            {
                return false;
            }
        }

        private static long CountTables(SqliteConnection connection, SqliteTransaction tx)
        {
            using (var cmd = connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%';";
                return Convert.ToInt64(cmd.ExecuteScalar());
            }
        }

        private static long CountTableNamed(SqliteConnection connection, SqliteTransaction tx, string name)
        {
            using (var cmd = connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @name;";
                cmd.Parameters.AddWithValue("@name", name);
                return Convert.ToInt64(cmd.ExecuteScalar());
            }
        }

        /// <summary>Number of rows in the named table. Used by the seeder to refuse non-empty targets.</summary>
        public long CountRows(string table)
        {
            if (table != "customer" && table != "app_user" && table != "policy") throw new ArgumentException("Unknown table.");
            using (var connection = Open())
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM " + table + ";";
                return Convert.ToInt64(cmd.ExecuteScalar());
            }
        }
    }

    public sealed class DatabaseUnavailableException : Exception
    {
        public DatabaseUnavailableException(string message, Exception inner) : base(message, inner) { }
    }

    internal static class Sql
    {
        public static SqliteCommand Command(SqliteConnection connection, SqliteTransaction tx, string sql)
        {
            var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            return cmd;
        }

        public static string Date(DateTime value) { return value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
        public static string Utc(DateTime value) { return value.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture); }
        public static DateTime ParseDate(string value) { return DateTime.ParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
        public static DateTime ParseUtc(string value) { return DateTime.Parse(value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime(); }
        public static string Money(decimal value) { return value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); }
        public static decimal ParseMoney(string value) { return decimal.Parse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture); }
    }
}
