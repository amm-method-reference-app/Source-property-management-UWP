using System;
using System.Collections.Generic;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Domain;

namespace PropertyInsurance.Core.Rules
{
    /// <summary>Claim validation, reserve, payment and fraud-scoring rules. Pure logic.</summary>
    public static class ClaimRules
    {
        public static readonly string[] AllowedCauses = { "FIRE", "WATER", "THEFT", "WIND", "OTHER" };

        public static void ValidateCause(string cause)
        {
            if (Array.IndexOf(AllowedCauses, cause) < 0)
            {
                throw new ArgumentException("Cause must be one of: " + string.Join(", ", AllowedCauses) + ".");
            }
        }

        public static void ValidateLossDate(DateTime lossDate, Policy policy, DateTime today)
        {
            if (lossDate.Date > today.Date) throw new ArgumentException("Loss date cannot be in the future.");
            if (lossDate.Date < policy.EffectiveDate.Date || lossDate.Date >= policy.ExpiryDate.Date)
            {
                throw new ArgumentException("Loss date must fall within the policy period.");
            }
        }

        public static void ValidateReserve(decimal newReserve, decimal paid)
        {
            if (newReserve < 0m) throw new ArgumentException("Reserve cannot be negative.");
            if (newReserve < paid) throw new ArgumentException("Reserve cannot be lower than amounts already paid.");
        }

        /// <summary>Validates a claim payment. Returns nothing; throws on any violation.</summary>
        public static void ValidatePayment(decimal amount, Claim claim, AppSettings settings, string actingRole)
        {
            if (amount <= 0m) throw new ArgumentException("Payment amount must be positive.");
            if (claim.Status != ClaimStatus.Open) throw new InvalidOperationException("Claim is closed.");
            if (amount > claim.Outstanding)
            {
                throw new InvalidOperationException("Payment exceeds outstanding reserve of " + claim.Outstanding.ToString("0.00") + ".");
            }
            if (amount > settings.ApprovalThreshold && actingRole != "ADMIN")
            {
                throw new InvalidOperationException("Payments above " + settings.ApprovalThreshold.ToString("0.00") + " require administrator approval.");
            }
        }

        public static void ValidateClose(Claim claim)
        {
            if (claim.Status != ClaimStatus.Open) throw new InvalidOperationException("Claim is already closed.");
            if (claim.Outstanding != 0m)
            {
                throw new InvalidOperationException("Claim cannot close while reserve outstanding is " + claim.Outstanding.ToString("0.00") + ".");
            }
        }

        /// <summary>
        /// Simple indicator-based fraud score: loss shortly after inception and repeat claims on the same policy.
        /// Returns the score and whether it reaches the SIU referral threshold.
        /// </summary>
        public static int ScoreFraud(DateTime lossDate, Policy policy, int priorClaimsOnPolicy, AppSettings settings)
        {
            int score = 0;
            if ((lossDate.Date - policy.EffectiveDate.Date).TotalDays <= settings.FraudWindowDays) score += 2;
            if (priorClaimsOnPolicy >= 1) score += 1;
            if (priorClaimsOnPolicy >= 2) score += 1;
            return score;
        }

        public static bool NeedsSiu(int score, AppSettings settings)
        {
            return score >= settings.FraudSiuThreshold;
        }

        public static IList<string> Describe(decimal reserve, decimal paid)
        {
            var list = new List<string>();
            list.Add("reserve " + reserve.ToString("0.00"));
            list.Add("paid " + paid.ToString("0.00"));
            return list;
        }
    }
}
