using System;
using Microsoft.Data.Sqlite;

namespace PropertyInsurance.Core.Data
{
    /// <summary>
    /// One connection plus (optionally) one transaction. A writable unit of work rolls back on dispose
    /// unless Commit() succeeded, so a thrown exception never leaves partial updates behind.
    /// </summary>
    public sealed class UnitOfWork : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly SqliteTransaction _tx;
        private bool _committed;
        private bool _disposed;

        public UnitOfWork(Database database, bool writable)
        {
            if (database == null) throw new ArgumentNullException("database");
            _connection = database.Open();
            try
            {
                if (writable) _tx = _connection.BeginTransaction();
            }
            catch
            {
                _connection.Dispose();
                throw;
            }
        }

        public SqliteConnection Connection { get { return _connection; } }

        public SqliteTransaction Tx { get { return _tx; } }

        public void Commit()
        {
            if (_tx == null) throw new InvalidOperationException("A read-only unit of work cannot commit.");
            if (_disposed) throw new ObjectDisposedException("UnitOfWork");
            _tx.Commit();
            _committed = true;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_tx != null)
            {
                if (!_committed)
                {
                    try { _tx.Rollback(); }
                    catch (SqliteException) { /* connection already broken; nothing was committed */ }
                }
                _tx.Dispose();
            }
            _connection.Dispose();
        }
    }

    /// <summary>Command helpers shared by repositories. Every value is a bound parameter.</summary>
    internal static class Cmd
    {
        /// <summary>Creates a command. Arguments are name/value pairs: "@name", value, "@name2", value2.</summary>
        public static SqliteCommand Create(UnitOfWork uow, string sql, params object[] pairs)
        {
            var cmd = uow.Connection.CreateCommand();
            cmd.Transaction = uow.Tx;
            cmd.CommandText = sql;
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                cmd.Parameters.AddWithValue((string)pairs[i], pairs[i + 1] ?? DBNull.Value);
            }
            return cmd;
        }

        public static int Execute(UnitOfWork uow, string sql, params object[] pairs)
        {
            using (var cmd = Create(uow, sql, pairs))
            {
                return cmd.ExecuteNonQuery();
            }
        }

        public static long LastInsertId(UnitOfWork uow)
        {
            using (var cmd = Create(uow, "SELECT last_insert_rowid();"))
            {
                return Convert.ToInt64(cmd.ExecuteScalar());
            }
        }

        public static long Count(UnitOfWork uow, string sql, params object[] pairs)
        {
            using (var cmd = Create(uow, sql, pairs))
            {
                return Convert.ToInt64(cmd.ExecuteScalar());
            }
        }

        public static System.Collections.Generic.List<T> ReadAll<T>(UnitOfWork uow, string sql, Func<SqliteDataReader, T> map, params object[] pairs)
        {
            var list = new System.Collections.Generic.List<T>();
            using (var cmd = Create(uow, sql, pairs))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read()) list.Add(map(reader));
            }
            return list;
        }

        public static T ReadOne<T>(UnitOfWork uow, string sql, Func<SqliteDataReader, T> map, params object[] pairs) where T : class
        {
            using (var cmd = Create(uow, sql, pairs))
            using (var reader = cmd.ExecuteReader())
            {
                return reader.Read() ? map(reader) : null;
            }
        }

        public static string NullIfBlank(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        public static string NullableText(SqliteDataReader r, int ordinal)
        {
            return r.IsDBNull(ordinal) ? null : r.GetString(ordinal);
        }
    }
}
