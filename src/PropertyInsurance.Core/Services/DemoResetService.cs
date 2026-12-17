using System;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Core.Services
{
    /// <summary>
    /// Erases business data in the labeled demo database so it can be re-seeded. Requires AdminManage,
    /// the exact typed phrase, and the demo marker. Keeps the schema and the app_meta marker.
    /// Not audited: audit_log is cleared in the same transaction. The UI states this before the reset.
    /// </summary>
    public static class DemoResetService
    {
        public const string RequiredPhrase = "RESET DEMO DATA";

        // Children before parents so foreign keys are never violated.
        private static readonly string[] Tables =
        {
            "payment", "claim", "policy", "property", "customer", "audit_log", "batch_job_log", "app_user"
        };

        public static void Reset(Database db, Session session, string typedPhrase)
        {
            Authorization.Require(session, Permission.AdminManage);
            if (!string.Equals(typedPhrase, RequiredPhrase, StringComparison.Ordinal))
            {
                throw new ArgumentException("Type exactly: " + RequiredPhrase);
            }
            if (!db.IsLabeledDemoDatabase())
            {
                throw new InvalidOperationException("Refusing to reset: the file is not the labeled demo database.");
            }

            using (var uow = new UnitOfWork(db, writable: true))
            {
                foreach (string table in Tables)
                {
                    Cmd.Execute(uow, "DELETE FROM " + table + ";");
                }
                uow.Commit();
            }
        }
    }
}
