using System;
using System.Collections.Generic;
using System.Globalization;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Security;
using PropertyInsurance.Core.Services;

namespace PropertyInsurance.Core.Reporting
{
    /// <summary>Filtered CSV reports. Each report states its generation time and returns a header even when empty.</summary>
    public sealed class ReportService
    {
        private readonly Database _db;
        private readonly IClock _clock;
        private readonly AppSettings _settings;
        private readonly PolicyRepository _policies = new PolicyRepository();
        private readonly ClaimRepository _claims = new ClaimRepository();
        private readonly PaymentRepository _payments = new PaymentRepository();
        private readonly AuditRepository _audit = new AuditRepository();

        public ReportService(Database db, IClock clock, AppSettings settings)
        {
            _db = db;
            _clock = clock;
            _settings = settings;
        }

        public string PolicyRegister(Session session, string status)
        {
            Authorization.Require(session, Permission.ReportExport);
            using (var uow = new UnitOfWork(_db, writable: false))
            {
                var rows = new List<IList<string>>();
                foreach (Policy p in _policies.Search(uow, status, string.Empty, _settings.MaxSearchResults))
                {
                    rows.Add(new List<string>
                    {
                        p.PolicyNumber, p.CustomerId.ToString(), p.PropertyId.ToString(), p.Status,
                        CsvWriter.Money(p.CoverageLimit), CsvWriter.Money(p.Premium),
                        p.EffectiveDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        p.ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), p.ReferralReason ?? string.Empty
                    });
                }
                return Header("Policy register", status ?? "ALL") +
                    CsvWriter.Build(new List<string> { "policy_number", "customer_id", "property_id", "status", "coverage", "premium", "effective", "expiry", "referral_reason" }, rows);
            }
        }

        public string ClaimsRegister(Session session, string status)
        {
            Authorization.Require(session, Permission.ReportExport);
            using (var uow = new UnitOfWork(_db, writable: false))
            {
                var rows = new List<IList<string>>();
                foreach (Claim c in _claims.Search(uow, status, _settings.MaxSearchResults))
                {
                    rows.Add(new List<string>
                    {
                        c.ClaimNumber, c.PolicyId.ToString(), c.LossDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        c.Cause, c.Status, CsvWriter.Money(c.Reserve), CsvWriter.Money(c.Paid), CsvWriter.Money(c.Outstanding),
                        c.FraudScore.ToString(CultureInfo.InvariantCulture), c.SiuReferral ? "Y" : "N"
                    });
                }
                return Header("Claims register", status ?? "ALL") +
                    CsvWriter.Build(new List<string> { "claim_number", "policy_id", "loss_date", "cause", "status", "reserve", "paid", "outstanding", "fraud_score", "siu" }, rows);
            }
        }

        public string AuditTrail(Session session, DateTime fromUtc, DateTime toUtc, string user)
        {
            Authorization.Require(session, Permission.AuditRead);
            using (var uow = new UnitOfWork(_db, writable: false))
            {
                var rows = new List<IList<string>>();
                foreach (AuditEntry a in _audit.Search(uow, user, fromUtc, toUtc, _settings.MaxSearchResults))
                {
                    rows.Add(new List<string>
                    {
                        a.OccurredUtc.ToString("o", CultureInfo.InvariantCulture), a.UserName, a.Action, a.Entity, a.EntityId, a.Outcome, a.Detail ?? string.Empty
                    });
                }
                return Header("Audit trail", user ?? "ALL users") +
                    CsvWriter.Build(new List<string> { "occurred_utc", "user", "action", "entity", "entity_id", "outcome", "detail" }, rows);
            }
        }

        private string Header(string title, string filter)
        {
            return "# " + title + " | filter: " + filter + " | generated (UTC): " +
                _clock.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\r\n";
        }
    }
}
