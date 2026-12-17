using System;
using System.Collections.Generic;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Rules;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Core.Services
{
    public sealed class BatchResult
    {
        public string JobName { get; set; }
        public int RecordsAffected { get; set; }
        public bool Succeeded { get; set; }
        public string Message { get; set; }
    }

    /// <summary>
    /// Repeatable jobs. Each job runs in one transaction: either every change applies or none does, and the
    /// run is logged to batch_job_log in a separate short transaction (so a failed run is still recorded).
    /// Jobs are idempotent: running twice does not expire or flag the same record twice.
    /// </summary>
    public sealed class BatchService : ServiceBase
    {
        private readonly PolicyRepository _policies = new PolicyRepository();
        private readonly ClaimRepository _claims = new ClaimRepository();
        private readonly BatchLogRepository _log = new BatchLogRepository();
        private readonly AppSettings _settings;

        public BatchService(Database db, IClock clock, AppSettings settings) : base(db, clock)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            _settings = settings;
        }

        /// <summary>Marks ACTIVE policies past their expiry date as EXPIRED.</summary>
        public BatchResult RunExpiration(Session session)
        {
            return RunJob(session, "EXPIRATION", uow =>
            {
                List<Policy> due = _policies.ActiveExpiredOn(uow, Clock.Today);
                foreach (Policy p in due)
                {
                    PolicyRules.RequireTransition(p.Status, PolicyStatus.Expired);
                    _policies.SetStatus(uow, p.Id, PolicyStatus.Expired);
                }
                return due.Count;
            });
        }

        /// <summary>Lists ACTIVE policies expiring in the next 60 days with no renewal quote. Returns the count only.</summary>
        public BatchResult RunRenewalNotice(Session session)
        {
            return RunJob(session, "RENEWAL_NOTICE", uow =>
            {
                return _policies.ExpiringWithoutRenewal(uow, Clock.Today, Clock.Today.AddDays(60)).Count;
            });
        }

        /// <summary>Re-scores every open claim and raises the SIU flag when the threshold is reached.</summary>
        public BatchResult RunFraudScoring(Session session)
        {
            return RunJob(session, "FRAUD_SCORING", uow =>
            {
                List<Claim> open = _claims.Search(uow, ClaimStatus.Open, _settings.MaxSearchResults);
                int changed = 0;
                foreach (Claim c in open)
                {
                    Policy p = _policies.Get(uow, c.PolicyId);
                    if (p == null) continue;
                    int prior = (int)_claims.CountForPolicy(uow, p.Id) - 1;
                    int score = ClaimRules.ScoreFraud(c.LossDate, p, Math.Max(prior, 0), _settings);
                    bool siu = ClaimRules.NeedsSiu(score, _settings);
                    if (score != c.FraudScore || siu != c.SiuReferral)
                    {
                        _claims.UpdateFraud(uow, c.Id, score, siu);
                        changed++;
                    }
                }
                return changed;
            });
        }

        /// <summary>Recomputes open claim reserves so outstanding never falls below zero or below paid amounts.</summary>
        public BatchResult RunReserveReview(Session session)
        {
            return RunJob(session, "RESERVE_REVIEW", uow =>
            {
                List<Claim> open = _claims.Search(uow, ClaimStatus.Open, _settings.MaxSearchResults);
                int changed = 0;
                foreach (Claim c in open)
                {
                    if (c.Reserve < c.Paid)
                    {
                        _claims.UpdateMoney(uow, c.Id, c.Paid, c.Paid);
                        changed++;
                    }
                }
                return changed;
            });
        }

        private BatchResult RunJob(Session session, string jobName, Func<UnitOfWork, int> body)
        {
            Authorization.Require(session, Permission.BatchRun);
            DateTime started = Clock.UtcNow;
            int records = 0;
            try
            {
                using (var uow = new UnitOfWork(Db, writable: true))
                {
                    records = body(uow);
                    Audit.Insert(uow, Clock.UtcNow, session.UserName, "BATCH_" + jobName, "batch_job_log", jobName, "SUCCESS", "records=" + records);
                    _log.Insert(uow, jobName, started, Clock.UtcNow, records, "SUCCESS", null);
                    uow.Commit();
                }
                return new BatchResult { JobName = jobName, RecordsAffected = records, Succeeded = true, Message = "Completed." };
            }
            catch (Exception ex)
            {
                // The job's changes were rolled back with its unit of work; record only the failure.
                using (var uow = new UnitOfWork(Db, writable: true))
                {
                    _log.Insert(uow, jobName, started, Clock.UtcNow, 0, "FAILED", ex.Message);
                    uow.Commit();
                }
                return new BatchResult { JobName = jobName, RecordsAffected = 0, Succeeded = false, Message = ex.Message };
            }
        }
    }
}
