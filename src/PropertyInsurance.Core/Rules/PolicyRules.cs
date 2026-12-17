using System;
using System.Collections.Generic;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Domain;

namespace PropertyInsurance.Core.Rules
{
    public sealed class PremiumResult
    {
        public decimal Premium { get; set; }
        public bool ReferralRequired { get; set; }
        public string ReferralReason { get; set; }
        public decimal ConstructionFactor { get; set; }
        public decimal ProtectionFactor { get; set; }
        public decimal RoofFactor { get; set; }
    }

    /// <summary>Pure rating and status rules. No data access; fully unit-testable.</summary>
    public static class PolicyRules
    {
        public const int TermMonths = 12;

        private static readonly Dictionary<string, decimal> ConstructionFactors = new Dictionary<string, decimal>
        {
            { "FRAME", 1.20m },
            { "MASONRY", 1.00m },
            { "FIRE_RESISTIVE", 0.85m }
        };

        private static readonly Dictionary<string, bool> Transitions = BuildTransitions();

        public static bool IsKnownConstruction(string construction)
        {
            return construction != null && ConstructionFactors.ContainsKey(construction);
        }

        public static PremiumResult Rate(decimal coverageLimit, Property property, AppSettings settings)
        {
            if (coverageLimit <= 0m) throw new ArgumentOutOfRangeException("coverageLimit");
            if (property == null) throw new ArgumentNullException("property");
            if (!IsKnownConstruction(property.Construction)) throw new ArgumentException("Unknown construction type.", "property");

            decimal constructionFactor = ConstructionFactors[property.Construction];
            decimal protectionFactor = ProtectionFactor(property.ProtectionClass);
            decimal roofFactor = property.RoofAgeYears > 15 ? 1.10m : 1.00m;

            decimal raw = (coverageLimit / 1000m) * settings.RatePerThousand
                          * constructionFactor * protectionFactor * roofFactor;
            decimal premium = Math.Round(raw, 2, MidpointRounding.AwayFromZero);
            if (premium < settings.MinimumPremium) premium = settings.MinimumPremium;

            var result = new PremiumResult
            {
                Premium = premium,
                ConstructionFactor = constructionFactor,
                ProtectionFactor = protectionFactor,
                RoofFactor = roofFactor,
                ReferralRequired = false
            };

            var reasons = new List<string>();
            if (coverageLimit > settings.ReferralCoverageLimit) reasons.Add("coverage above referral limit");
            if (property.ProtectionClass >= settings.ReferralProtectionClass) reasons.Add("protection class at or above referral class");
            if (property.RoofAgeYears > settings.ReferralRoofAgeYears) reasons.Add("roof older than referral age");
            if (reasons.Count > 0)
            {
                result.ReferralRequired = true;
                result.ReferralReason = string.Join("; ", reasons);
            }
            return result;
        }

        public static decimal ProtectionFactor(int protectionClass)
        {
            if (protectionClass < 1 || protectionClass > 10) throw new ArgumentOutOfRangeException("protectionClass");
            if (protectionClass <= 3) return 0.90m;
            if (protectionClass <= 6) return 1.00m;
            if (protectionClass <= 8) return 1.15m;
            return 1.35m;
        }

        public static DateTime ComputeExpiry(DateTime effective)
        {
            return effective.Date.AddMonths(TermMonths);
        }

        public static bool CanTransition(string from, string to)
        {
            return Transitions.ContainsKey(from + ">" + to);
        }

        public static void RequireTransition(string from, string to)
        {
            if (!CanTransition(from, to))
            {
                throw new InvalidOperationException("Policy cannot move from " + from + " to " + to + ".");
            }
        }

        private static Dictionary<string, bool> BuildTransitions()
        {
            var t = new Dictionary<string, bool>();
            Add(t, PolicyStatus.Quoted, PolicyStatus.Active);     // bind
            Add(t, PolicyStatus.Quoted, PolicyStatus.Referred);   // refer to underwriting
            Add(t, PolicyStatus.Quoted, PolicyStatus.Declined);
            Add(t, PolicyStatus.Referred, PolicyStatus.Quoted);   // underwriter approves
            Add(t, PolicyStatus.Referred, PolicyStatus.Declined); // underwriter declines
            Add(t, PolicyStatus.Active, PolicyStatus.Cancelled);
            Add(t, PolicyStatus.Cancelled, PolicyStatus.Active);  // reinstatement
            Add(t, PolicyStatus.Active, PolicyStatus.Expired);    // expiration batch
            return t;
        }

        private static void Add(Dictionary<string, bool> t, string from, string to)
        {
            t[from + ">" + to] = true;
        }
    }
}
