using System;

namespace PropertyInsurance.Core.Domain
{
    /// <summary>Synthetic customer record. Dates are stored as yyyy-MM-dd text in SQLite.</summary>
    public sealed class Customer
    {
        public long Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public DateTime DateOfBirth { get; set; }
        public string PostalCode { get; set; }
        public string Email { get; set; }
        public DateTime CreatedUtc { get; set; }
    }

    public sealed class Property
    {
        public long Id { get; set; }
        public long CustomerId { get; set; }
        public string Address { get; set; }
        public string PostalCode { get; set; }
        public string Construction { get; set; }
        public int ProtectionClass { get; set; }
        public int RoofAgeYears { get; set; }
    }

    public static class PolicyStatus
    {
        public const string Quoted = "QUOTED";
        public const string Referred = "REFERRED";
        public const string Active = "ACTIVE";
        public const string Cancelled = "CANCELLED";
        public const string Expired = "EXPIRED";
        public const string Declined = "DECLINED";
    }

    public sealed class Policy
    {
        public long Id { get; set; }
        public string PolicyNumber { get; set; }
        public long CustomerId { get; set; }
        public long PropertyId { get; set; }
        public decimal CoverageLimit { get; set; }
        public decimal Premium { get; set; }
        public DateTime EffectiveDate { get; set; }
        public DateTime ExpiryDate { get; set; }
        public string Status { get; set; }
        public bool ReferralRequired { get; set; }
        public string ReferralReason { get; set; }
    }

    public static class ClaimStatus
    {
        public const string Open = "OPEN";
        public const string Closed = "CLOSED";
    }

    public sealed class Claim
    {
        public long Id { get; set; }
        public string ClaimNumber { get; set; }
        public long PolicyId { get; set; }
        public DateTime LossDate { get; set; }
        public DateTime ReportedUtc { get; set; }
        public string Cause { get; set; }
        public string Status { get; set; }
        public decimal Reserve { get; set; }
        public decimal Paid { get; set; }
        public int FraudScore { get; set; }
        public bool SiuReferral { get; set; }
        public decimal Outstanding { get { return Reserve - Paid; } }
    }

    public static class PaymentKind
    {
        public const string Premium = "PREMIUM";
        public const string Claim = "CLAIM";
    }

    public sealed class Payment
    {
        public long Id { get; set; }
        public long PolicyId { get; set; }
        public long? ClaimId { get; set; }
        public string Kind { get; set; }
        public decimal Amount { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedBy { get; set; }
    }

    /// <summary>User row. The password hash is deliberately not part of this model.</summary>
    public sealed class AppUser
    {
        public long Id { get; set; }
        public string UserName { get; set; }
        public string FullName { get; set; }
        public string Role { get; set; }
        public bool IsActive { get; set; }
        public int FailedAttempts { get; set; }
        public DateTime? LockedUntilUtc { get; set; }
    }

    public sealed class AuditEntry
    {
        public long Id { get; set; }
        public DateTime OccurredUtc { get; set; }
        public string UserName { get; set; }
        public string Action { get; set; }
        public string Entity { get; set; }
        public string EntityId { get; set; }
        public string Outcome { get; set; }
        public string Detail { get; set; }
    }
}
