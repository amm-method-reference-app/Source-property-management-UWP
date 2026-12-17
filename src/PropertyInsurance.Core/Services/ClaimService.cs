using System;
using System.Collections.Generic;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Rules;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Core.Services
{
    /// <summary>
    /// First notice of loss, reserves, payments, fraud scoring and closure. Money changes and their audit rows
    /// commit together, so a failed payment leaves the reserve and paid totals untouched.
    /// </summary>
    public sealed class ClaimService : ServiceBase
    {
        private readonly PolicyRepository _policies = new PolicyRepository();
        private readonly ClaimRepository _claims = new ClaimRepository();
        private readonly PaymentRepository _payments = new PaymentRepository();
        private readonly AppSettings _settings;

        public ClaimService(Database db, IClock clock, AppSettings settings) : base(db, clock)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            _settings = settings;
        }

        public Claim FileClaim(Session session, long policyId, DateTime lossDate, string cause, decimal initialReserve)
        {
            ClaimRules.ValidateCause(cause);
            if (initialReserve < 0m) throw new ArgumentException("Initial reserve cannot be negative.");

            return Write(session, Permission.ClaimFile, "FILE_CLAIM", "claim", uow =>
            {
                Policy policy = _policies.Get(uow, policyId);
                if (policy == null) throw new ArgumentException("Policy not found.");
                if (policy.Status != PolicyStatus.Active) throw new InvalidOperationException("Claims can only be filed against an ACTIVE policy.");
                ClaimRules.ValidateLossDate(lossDate, policy, Clock.Today);

                int prior = (int)_claims.CountForPolicy(uow, policyId);
                int score = ClaimRules.ScoreFraud(lossDate, policy, prior, _settings);
                bool siu = ClaimRules.NeedsSiu(score, _settings);

                var claim = new Claim
                {
                    PolicyId = policyId,
                    LossDate = lossDate.Date,
                    ReportedUtc = Clock.UtcNow,
                    Cause = cause,
                    Status = ClaimStatus.Open,
                    Reserve = initialReserve,
                    Paid = 0m,
                    FraudScore = score,
                    SiuReferral = siu
                };
                long id = _claims.Insert(uow, claim);
                return Tuple.Create(_claims.Get(uow, id), id.ToString());
            });
        }

        public void SetReserve(Session session, long claimId, decimal newReserve)
        {
            Write(session, Permission.ClaimReserve, "SET_RESERVE", "claim", uow =>
            {
                Claim c = RequireOpen(uow, claimId);
                ClaimRules.ValidateReserve(newReserve, c.Paid);
                _claims.UpdateMoney(uow, claimId, newReserve, c.Paid);
                return Tuple.Create(true, c.ClaimNumber);
            });
        }

        /// <summary>Pays against the claim. The payment row, the claim paid total, and the audit row commit together.</summary>
        public void Pay(Session session, long claimId, decimal amount)
        {
            Write(session, Permission.ClaimPay, "PAY_CLAIM", "claim", uow =>
            {
                Claim c = RequireOpen(uow, claimId);
                ClaimRules.ValidatePayment(amount, c, _settings, session.Role);

                _payments.Insert(uow, new Payment
                {
                    PolicyId = c.PolicyId,
                    ClaimId = c.Id,
                    Kind = PaymentKind.Claim,
                    Amount = amount,
                    CreatedBy = session.UserName
                }, Clock.UtcNow);

                decimal newPaid = c.Paid + amount;
                _claims.UpdateMoney(uow, claimId, c.Reserve, newPaid);
                return Tuple.Create(true, c.ClaimNumber);
            });
        }

        public void Close(Session session, long claimId)
        {
            Write(session, Permission.ClaimClose, "CLOSE_CLAIM", "claim", uow =>
            {
                Claim c = RequireOpen(uow, claimId);
                ClaimRules.ValidateClose(c);
                _claims.UpdateStatus(uow, claimId, ClaimStatus.Closed);
                return Tuple.Create(true, c.ClaimNumber);
            });
        }

        public Claim Get(Session session, long id)
        {
            Authorization.Require(session, Permission.ReportExport);
            return Read(uow => _claims.Get(uow, id));
        }

        public List<Claim> Search(Session session, string status, int limit)
        {
            Authorization.Require(session, Permission.ReportExport);
            int bounded = Math.Min(Math.Max(limit, 1), _settings.MaxSearchResults);
            return Read(uow => _claims.Search(uow, status, bounded));
        }

        private Claim RequireOpen(UnitOfWork uow, long claimId)
        {
            Claim c = _claims.Get(uow, claimId);
            if (c == null) throw new ArgumentException("Claim not found.");
            return c;
        }
    }
}
