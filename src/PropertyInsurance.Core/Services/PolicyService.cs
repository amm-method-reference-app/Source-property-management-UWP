using System;
using System.Collections.Generic;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Rules;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Core.Services
{
    public sealed class QuoteRequest
    {
        public long CustomerId { get; set; }
        public long PropertyId { get; set; }
        public decimal CoverageLimit { get; set; }
        public DateTime EffectiveDate { get; set; }
    }

    /// <summary>Quote, bind, referral, cancel, reinstate and renewal. All status changes go through PolicyRules.</summary>
    public sealed class PolicyService : ServiceBase
    {
        private readonly CustomerRepository _customers = new CustomerRepository();
        private readonly PropertyRepository _properties = new PropertyRepository();
        private readonly PolicyRepository _policies = new PolicyRepository();
        private readonly AppSettings _settings;

        public PolicyService(Database db, IClock clock, AppSettings settings) : base(db, clock)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            _settings = settings;
        }

        public Policy Quote(Session session, QuoteRequest request)
        {
            string coverageError = Validation.CoverageLimit(request.CoverageLimit);
            if (coverageError != null) throw new ArgumentException(coverageError);
            if (request.EffectiveDate.Date < Clock.Today.AddDays(-1)) throw new ArgumentException("Effective date cannot be in the past.");

            return Write(session, Permission.PolicyQuote, "QUOTE_POLICY", "policy", uow =>
            {
                var customer = _customers.Get(uow, request.CustomerId);
                if (customer == null) throw new ArgumentException("Customer not found.");
                var property = _properties.Get(uow, request.PropertyId);
                if (property == null || property.CustomerId != customer.Id) throw new ArgumentException("Property does not belong to this customer.");

                PremiumResult rated = PolicyRules.Rate(request.CoverageLimit, property, _settings);
                var policy = new Policy
                {
                    CustomerId = customer.Id,
                    PropertyId = property.Id,
                    CoverageLimit = request.CoverageLimit,
                    Premium = rated.Premium,
                    EffectiveDate = request.EffectiveDate.Date,
                    ExpiryDate = PolicyRules.ComputeExpiry(request.EffectiveDate),
                    Status = rated.ReferralRequired ? PolicyStatus.Referred : PolicyStatus.Quoted,
                    ReferralRequired = rated.ReferralRequired,
                    ReferralReason = rated.ReferralReason
                };
                long id = _policies.Insert(uow, policy);
                return Tuple.Create(Get(uow, id), id.ToString());
            });
        }

        /// <summary>Binds a quote to ACTIVE. Referred policies cannot be bound until an underwriter decides.</summary>
        public void Bind(Session session, long policyId)
        {
            Write(session, Permission.PolicyBind, "BIND_POLICY", "policy", uow =>
            {
                Policy p = RequireExisting(uow, policyId);
                PolicyRules.RequireTransition(p.Status, PolicyStatus.Active);
                _policies.SetStatus(uow, policyId, PolicyStatus.Active);
                return Tuple.Create(true, p.PolicyNumber);
            });
        }

        /// <summary>Underwriter decision on a referred policy. Approve returns it to QUOTED so it can then be bound.</summary>
        public void DecideReferral(Session session, long policyId, bool approve)
        {
            Write(session, Permission.PolicyReferralDecision, approve ? "REFERRAL_APPROVE" : "REFERRAL_DECLINE", "policy", uow =>
            {
                Policy p = RequireExisting(uow, policyId);
                string target = approve ? PolicyStatus.Quoted : PolicyStatus.Declined;
                PolicyRules.RequireTransition(p.Status, target);
                _policies.SetReferralDecision(uow, policyId, approve ? false : p.ReferralRequired, target);
                return Tuple.Create(true, p.PolicyNumber);
            });
        }

        public void Cancel(Session session, long policyId)
        {
            Write(session, Permission.PolicyCancel, "CANCEL_POLICY", "policy", uow =>
            {
                Policy p = RequireExisting(uow, policyId);
                PolicyRules.RequireTransition(p.Status, PolicyStatus.Cancelled);
                _policies.SetStatus(uow, policyId, PolicyStatus.Cancelled);
                return Tuple.Create(true, p.PolicyNumber);
            });
        }

        public void Reinstate(Session session, long policyId)
        {
            Write(session, Permission.PolicyReinstate, "REINSTATE_POLICY", "policy", uow =>
            {
                Policy p = RequireExisting(uow, policyId);
                PolicyRules.RequireTransition(p.Status, PolicyStatus.Active);
                _policies.SetStatus(uow, policyId, PolicyStatus.Active);
                return Tuple.Create(true, p.PolicyNumber);
            });
        }

        public Policy Get(UnitOfWork uow, long id)
        {
            return _policies.Get(uow, id);
        }

        public Policy Get(Session session, long id)
        {
            Authorization.Require(session, Permission.ReportExport);
            return Read(uow => _policies.Get(uow, id));
        }

        public List<Policy> Search(Session session, string status, string number, int limit)
        {
            Authorization.Require(session, Permission.ReportExport);
            int bounded = Math.Min(Math.Max(limit, 1), _settings.MaxSearchResults);
            return Read(uow => _policies.Search(uow, status, number, bounded));
        }

        private Policy RequireExisting(UnitOfWork uow, long id)
        {
            Policy p = _policies.Get(uow, id);
            if (p == null) throw new ArgumentException("Policy not found.");
            return p;
        }
    }
}
