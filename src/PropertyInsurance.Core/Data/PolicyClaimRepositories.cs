using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using PropertyInsurance.Core.Domain;

namespace PropertyInsurance.Core.Data
{
    public sealed class PolicyRepository
    {
        private const string Columns =
            "id, policy_number, customer_id, property_id, coverage_limit, premium, effective_date, expiry_date, " +
            "status, referral_required, referral_reason";

        public long Insert(UnitOfWork uow, Policy p)
        {
            long next = Cmd.Count(uow, "SELECT COALESCE(MAX(id), 0) + 1 FROM policy;");
            string number = "POL-" + next.ToString("D6");
            Cmd.Execute(uow,
                "INSERT INTO policy (policy_number, customer_id, property_id, coverage_limit, premium, effective_date, " +
                "expiry_date, status, referral_required, referral_reason) " +
                "VALUES (@num, @cust, @prop, @limit, @prem, @eff, @exp, @status, @ref, @reason);",
                "@num", number, "@cust", p.CustomerId, "@prop", p.PropertyId,
                "@limit", Sql.Money(p.CoverageLimit), "@prem", Sql.Money(p.Premium),
                "@eff", Sql.Date(p.EffectiveDate), "@exp", Sql.Date(p.ExpiryDate),
                "@status", p.Status, "@ref", p.ReferralRequired ? 1 : 0, "@reason", Cmd.NullIfBlank(p.ReferralReason));
            return Cmd.LastInsertId(uow);
        }

        public Policy Get(UnitOfWork uow, long id)
        {
            return Cmd.ReadOne(uow, "SELECT " + Columns + " FROM policy WHERE id = @id;", Map, "@id", id);
        }

        public List<Policy> ListForCustomer(UnitOfWork uow, long customerId)
        {
            return Cmd.ReadAll(uow, "SELECT " + Columns + " FROM policy WHERE customer_id = @cust ORDER BY effective_date DESC, id;",
                Map, "@cust", customerId);
        }

        public List<Policy> Search(UnitOfWork uow, string status, string number, int limit)
        {
            string pattern = "%" + (number ?? string.Empty).Trim().Replace("%", string.Empty).Replace("_", string.Empty) + "%";
            string statusFilter = string.IsNullOrEmpty(status) ? "%" : status;
            return Cmd.ReadAll(uow,
                "SELECT " + Columns + " FROM policy WHERE status LIKE @status AND policy_number LIKE @num " +
                "ORDER BY id LIMIT @limit;",
                Map, "@status", statusFilter, "@num", pattern, "@limit", limit);
        }

        /// <summary>Active policies whose term has ended on or before the given date.</summary>
        public List<Policy> ActiveExpiredOn(UnitOfWork uow, DateTime asOf)
        {
            return Cmd.ReadAll(uow,
                "SELECT " + Columns + " FROM policy WHERE status = 'ACTIVE' AND expiry_date <= @asof ORDER BY id;",
                Map, "@asof", Sql.Date(asOf));
        }

        /// <summary>Active policies expiring within the window and with no renewal already quoted for the same property.</summary>
        public List<Policy> ExpiringWithoutRenewal(UnitOfWork uow, DateTime from, DateTime to)
        {
            return Cmd.ReadAll(uow,
                "SELECT " + Columns + " FROM policy p WHERE p.status = 'ACTIVE' AND p.expiry_date > @from AND p.expiry_date <= @to " +
                "AND NOT EXISTS (SELECT 1 FROM policy r WHERE r.property_id = p.property_id AND r.effective_date = p.expiry_date " +
                "AND r.status IN ('QUOTED','REFERRED','ACTIVE')) ORDER BY p.id;",
                Map, "@from", Sql.Date(from), "@to", Sql.Date(to));
        }

        public int SetStatus(UnitOfWork uow, long id, string status)
        {
            return Cmd.Execute(uow, "UPDATE policy SET status = @status WHERE id = @id;", "@status", status, "@id", id);
        }

        public void SetReferralDecision(UnitOfWork uow, long id, bool referralRequired, string status)
        {
            Cmd.Execute(uow, "UPDATE policy SET referral_required = @ref, status = @status WHERE id = @id;",
                "@ref", referralRequired ? 1 : 0, "@status", status, "@id", id);
        }

        public static Policy Map(SqliteDataReader r)
        {
            return new Policy
            {
                Id = r.GetInt64(0),
                PolicyNumber = r.GetString(1),
                CustomerId = r.GetInt64(2),
                PropertyId = r.GetInt64(3),
                CoverageLimit = Sql.ParseMoney(r.GetString(4)),
                Premium = Sql.ParseMoney(r.GetString(5)),
                EffectiveDate = Sql.ParseDate(r.GetString(6)),
                ExpiryDate = Sql.ParseDate(r.GetString(7)),
                Status = r.GetString(8),
                ReferralRequired = r.GetInt32(9) == 1,
                ReferralReason = Cmd.NullableText(r, 10)
            };
        }
    }

    public sealed class ClaimRepository
    {
        private const string Columns =
            "id, claim_number, policy_id, loss_date, reported_utc, cause, status, reserve_amount, paid_amount, fraud_score, siu_referral";

        public long Insert(UnitOfWork uow, Claim c)
        {
            long next = Cmd.Count(uow, "SELECT COALESCE(MAX(id), 0) + 1 FROM claim;");
            Cmd.Execute(uow,
                "INSERT INTO claim (claim_number, policy_id, loss_date, reported_utc, cause, status, reserve_amount, " +
                "paid_amount, fraud_score, siu_referral) VALUES (@num, @pol, @loss, @reported, @cause, @status, @reserve, " +
                "@paid, @fraud, @siu);",
                "@num", "CLM-" + next.ToString("D6"), "@pol", c.PolicyId, "@loss", Sql.Date(c.LossDate),
                "@reported", Sql.Utc(c.ReportedUtc), "@cause", c.Cause, "@status", c.Status,
                "@reserve", Sql.Money(c.Reserve), "@paid", Sql.Money(c.Paid), "@fraud", c.FraudScore,
                "@siu", c.SiuReferral ? 1 : 0);
            return Cmd.LastInsertId(uow);
        }

        public Claim Get(UnitOfWork uow, long id)
        {
            return Cmd.ReadOne(uow, "SELECT " + Columns + " FROM claim WHERE id = @id;", Map, "@id", id);
        }

        public List<Claim> ListForPolicy(UnitOfWork uow, long policyId)
        {
            return Cmd.ReadAll(uow, "SELECT " + Columns + " FROM claim WHERE policy_id = @pol ORDER BY id;", Map, "@pol", policyId);
        }

        public List<Claim> Search(UnitOfWork uow, string status, int limit)
        {
            string statusFilter = string.IsNullOrEmpty(status) ? "%" : status;
            return Cmd.ReadAll(uow, "SELECT " + Columns + " FROM claim WHERE status LIKE @status ORDER BY id LIMIT @limit;",
                Map, "@status", statusFilter, "@limit", limit);
        }

        public long CountForPolicy(UnitOfWork uow, long policyId)
        {
            return Cmd.Count(uow, "SELECT COUNT(*) FROM claim WHERE policy_id = @pol;", "@pol", policyId);
        }

        public void UpdateMoney(UnitOfWork uow, long id, decimal reserve, decimal paid)
        {
            Cmd.Execute(uow, "UPDATE claim SET reserve_amount = @reserve, paid_amount = @paid WHERE id = @id;",
                "@reserve", Sql.Money(reserve), "@paid", Sql.Money(paid), "@id", id);
        }

        public void UpdateStatus(UnitOfWork uow, long id, string status)
        {
            Cmd.Execute(uow, "UPDATE claim SET status = @status WHERE id = @id;", "@status", status, "@id", id);
        }

        public void UpdateFraud(UnitOfWork uow, long id, int score, bool siu)
        {
            Cmd.Execute(uow, "UPDATE claim SET fraud_score = @score, siu_referral = @siu WHERE id = @id;",
                "@score", score, "@siu", siu ? 1 : 0, "@id", id);
        }

        public static Claim Map(SqliteDataReader r)
        {
            return new Claim
            {
                Id = r.GetInt64(0),
                ClaimNumber = r.GetString(1),
                PolicyId = r.GetInt64(2),
                LossDate = Sql.ParseDate(r.GetString(3)),
                ReportedUtc = Sql.ParseUtc(r.GetString(4)),
                Cause = r.GetString(5),
                Status = r.GetString(6),
                Reserve = Sql.ParseMoney(r.GetString(7)),
                Paid = Sql.ParseMoney(r.GetString(8)),
                FraudScore = r.GetInt32(9),
                SiuReferral = r.GetInt32(10) == 1
            };
        }
    }

    public sealed class PaymentRepository
    {
        public long Insert(UnitOfWork uow, Payment p, DateTime nowUtc)
        {
            Cmd.Execute(uow,
                "INSERT INTO payment (policy_id, claim_id, kind, amount, created_utc, created_by) " +
                "VALUES (@pol, @claim, @kind, @amount, @created, @by);",
                "@pol", p.PolicyId, "@claim", p.ClaimId, "@kind", p.Kind, "@amount", Sql.Money(p.Amount),
                "@created", Sql.Utc(nowUtc), "@by", p.CreatedBy);
            return Cmd.LastInsertId(uow);
        }

        public decimal SumForPolicy(UnitOfWork uow, long policyId, string kind)
        {
            decimal total = 0m;
            using (var cmd = Cmd.Create(uow, "SELECT amount FROM payment WHERE policy_id = @pol AND kind = @kind;",
                "@pol", policyId, "@kind", kind))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read()) total += Sql.ParseMoney(reader.GetString(0));
            }
            return total;
        }

        public decimal SumForClaim(UnitOfWork uow, long claimId)
        {
            decimal total = 0m;
            using (var cmd = Cmd.Create(uow, "SELECT amount FROM payment WHERE claim_id = @claim;", "@claim", claimId))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read()) total += Sql.ParseMoney(reader.GetString(0));
            }
            return total;
        }

        public List<Payment> ListForPolicy(UnitOfWork uow, long policyId)
        {
            return Cmd.ReadAll(uow,
                "SELECT id, policy_id, claim_id, kind, amount, created_utc, created_by FROM payment WHERE policy_id = @pol ORDER BY id;",
                Map, "@pol", policyId);
        }

        public static Payment Map(SqliteDataReader r)
        {
            return new Payment
            {
                Id = r.GetInt64(0),
                PolicyId = r.GetInt64(1),
                ClaimId = r.IsDBNull(2) ? (long?)null : r.GetInt64(2),
                Kind = r.GetString(3),
                Amount = Sql.ParseMoney(r.GetString(4)),
                CreatedUtc = Sql.ParseUtc(r.GetString(5)),
                CreatedBy = r.GetString(6)
            };
        }
    }
}
