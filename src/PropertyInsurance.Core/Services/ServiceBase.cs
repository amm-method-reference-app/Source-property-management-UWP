using System;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Core.Services
{
    /// <summary>Injectable time source so rules and batch jobs can be tested with fixed dates.</summary>
    public interface IClock
    {
        DateTime UtcNow { get; }
        DateTime Today { get; }
    }

    public sealed class SystemClock : IClock
    {
        public DateTime UtcNow { get { return DateTime.UtcNow; } }
        public DateTime Today { get { return DateTime.Today; } }
    }

    public sealed class FixedClock : IClock
    {
        private readonly DateTime _utc;
        public FixedClock(DateTime utc) { _utc = utc; }
        public DateTime UtcNow { get { return _utc; } }
        public DateTime Today { get { return _utc.Date; } }
    }

    /// <summary>
    /// Common path for every protected write: authorize, open one writable unit of work, run the body,
    /// write the audit row in the same transaction, and commit. Denials and failures are audited separately
    /// because their transaction is rolled back.
    /// </summary>
    public abstract class ServiceBase
    {
        protected readonly Database Db;
        protected readonly IClock Clock;
        protected readonly AuditRepository Audit = new AuditRepository();

        protected ServiceBase(Database db, IClock clock)
        {
            if (db == null) throw new ArgumentNullException("db");
            if (clock == null) throw new ArgumentNullException("clock");
            Db = db;
            Clock = clock;
        }

        protected T Write<T>(Session session, Permission permission, string action, string entity,
            Func<UnitOfWork, Tuple<T, string>> body)
        {
            string user = session == null ? null : session.UserName;
            try
            {
                Authorization.Require(session, permission);
            }
            catch (UnauthorizedAccessException ex)
            {
                AuditOutsideTransaction(user, action, entity, null, "DENIED", ex.Message);
                throw;
            }

            Tuple<T, string> outcome = null;
            Exception failure = null;
            using (var uow = new UnitOfWork(Db, writable: true))
            {
                try
                {
                    outcome = body(uow);
                    Audit.Insert(uow, Clock.UtcNow, user, action, entity, outcome.Item2, "SUCCESS", null);
                    uow.Commit();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            }

            // The failed unit of work has now been rolled back (its dispose ran), so the failure audit
            // can be written in its own transaction without contending for the same write lock.
            if (failure != null)
            {
                AuditOutsideTransaction(user, action, entity, null, "FAILED", failure.Message);
                throw failure;
            }
            return outcome.Item1;
        }

        protected T Read<T>(Func<UnitOfWork, T> body)
        {
            using (var uow = new UnitOfWork(Db, writable: false))
            {
                return body(uow);
            }
        }

        private void AuditOutsideTransaction(string user, string action, string entity, string entityId, string outcome, string detail)
        {
            try
            {
                using (var uow = new UnitOfWork(Db, writable: true))
                {
                    Audit.Insert(uow, Clock.UtcNow, user, action, entity, entityId, outcome, Truncate(detail));
                    uow.Commit();
                }
            }
            catch (Exception)
            {
                // Audit writes must never mask the original error; the failure is surfaced by the caller.
            }
        }

        private static string Truncate(string text)
        {
            if (text == null) return null;
            return text.Length <= 400 ? text : text.Substring(0, 400);
        }
    }
}
