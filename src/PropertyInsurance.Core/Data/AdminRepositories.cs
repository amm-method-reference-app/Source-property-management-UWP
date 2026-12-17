using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using PropertyInsurance.Core.Domain;

namespace PropertyInsurance.Core.Data
{
    /// <summary>A user row plus its stored hash. Only the authentication service should read the hash.</summary>
    public sealed class UserCredential
    {
        public AppUser User { get; set; }
        public string PasswordHash { get; set; }
    }

    public sealed class UserRepository
    {
        private const string Columns =
            "id, user_name, full_name, role, is_active, failed_attempts, locked_until_utc, password_hash";

        public UserCredential FindCredential(UnitOfWork uow, string userName)
        {
            return Cmd.ReadOne(uow, "SELECT " + Columns + " FROM app_user WHERE user_name = @name;", MapCredential, "@name", userName);
        }

        public AppUser Get(UnitOfWork uow, long id)
        {
            var c = Cmd.ReadOne(uow, "SELECT " + Columns + " FROM app_user WHERE id = @id;", MapCredential, "@id", id);
            return c == null ? null : c.User;
        }

        public List<AppUser> List(UnitOfWork uow)
        {
            return Cmd.ReadAll(uow, "SELECT " + Columns + " FROM app_user ORDER BY user_name;",
                r => MapCredential(r).User);
        }

        public void Insert(UnitOfWork uow, string userName, string fullName, string role, string passwordHash, DateTime nowUtc)
        {
            Cmd.Execute(uow,
                "INSERT INTO app_user (user_name, full_name, role, password_hash, is_active, failed_attempts, password_set_utc) " +
                "VALUES (@name, @full, @role, @hash, 1, 0, @set);",
                "@name", userName, "@full", fullName, "@role", role, "@hash", passwordHash, "@set", Sql.Utc(nowUtc));
        }

        public void RecordFailure(UnitOfWork uow, long id, int attempts, DateTime? lockedUntilUtc)
        {
            Cmd.Execute(uow, "UPDATE app_user SET failed_attempts = @n, locked_until_utc = @until WHERE id = @id;",
                "@n", attempts, "@until", lockedUntilUtc.HasValue ? Sql.Utc(lockedUntilUtc.Value) : null, "@id", id);
        }

        public void RecordSuccess(UnitOfWork uow, long id)
        {
            Cmd.Execute(uow, "UPDATE app_user SET failed_attempts = 0, locked_until_utc = NULL WHERE id = @id;", "@id", id);
        }

        public void SetPassword(UnitOfWork uow, long id, string hash, DateTime nowUtc)
        {
            Cmd.Execute(uow, "UPDATE app_user SET password_hash = @hash, password_set_utc = @set, failed_attempts = 0 WHERE id = @id;",
                "@hash", hash, "@set", Sql.Utc(nowUtc), "@id", id);
        }

        private static UserCredential MapCredential(SqliteDataReader r)
        {
            DateTime? locked = r.IsDBNull(6) ? (DateTime?)null : Sql.ParseUtc(r.GetString(6));
            return new UserCredential
            {
                User = new AppUser
                {
                    Id = r.GetInt64(0),
                    UserName = r.GetString(1),
                    FullName = r.GetString(2),
                    Role = r.GetString(3),
                    IsActive = r.GetInt32(4) == 1,
                    FailedAttempts = r.GetInt32(5),
                    LockedUntilUtc = locked
                },
                PasswordHash = r.GetString(7)
            };
        }
    }

    public sealed class AuditRepository
    {
        public void Insert(UnitOfWork uow, DateTime nowUtc, string user, string action, string entity, string entityId,
            string outcome, string detail)
        {
            Cmd.Execute(uow,
                "INSERT INTO audit_log (occurred_utc, user_name, action, entity, entity_id, outcome, detail) " +
                "VALUES (@at, @user, @action, @entity, @id, @outcome, @detail);",
                "@at", Sql.Utc(nowUtc), "@user", user ?? "anonymous", "@action", action, "@entity", entity,
                "@id", entityId ?? string.Empty, "@outcome", outcome, "@detail", Cmd.NullIfBlank(detail));
        }

        public List<AuditEntry> Search(UnitOfWork uow, string user, DateTime fromUtc, DateTime toUtc, int limit)
        {
            string userFilter = string.IsNullOrWhiteSpace(user) ? "%" : "%" + user.Trim().Replace("%", string.Empty) + "%";
            return Cmd.ReadAll(uow,
                "SELECT id, occurred_utc, user_name, action, entity, entity_id, outcome, detail FROM audit_log " +
                "WHERE user_name LIKE @user AND occurred_utc >= @from AND occurred_utc < @to ORDER BY id DESC LIMIT @limit;",
                r => new AuditEntry
                {
                    Id = r.GetInt64(0),
                    OccurredUtc = Sql.ParseUtc(r.GetString(1)),
                    UserName = r.GetString(2),
                    Action = r.GetString(3),
                    Entity = r.GetString(4),
                    EntityId = r.GetString(5),
                    Outcome = r.GetString(6),
                    Detail = Cmd.NullableText(r, 7)
                },
                "@user", userFilter, "@from", Sql.Utc(fromUtc), "@to", Sql.Utc(toUtc), "@limit", limit);
        }
    }

    public sealed class BatchLogRepository
    {
        public void Insert(UnitOfWork uow, string jobName, DateTime startedUtc, DateTime finishedUtc, int records,
            string outcome, string message)
        {
            Cmd.Execute(uow,
                "INSERT INTO batch_job_log (job_name, started_utc, finished_utc, records_affected, outcome, message) " +
                "VALUES (@job, @start, @finish, @n, @outcome, @msg);",
                "@job", jobName, "@start", Sql.Utc(startedUtc), "@finish", Sql.Utc(finishedUtc), "@n", records,
                "@outcome", outcome, "@msg", Cmd.NullIfBlank(message));
        }
    }
}
