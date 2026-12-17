using System;
using System.Collections.Generic;
using System.Globalization;

namespace PropertyInsurance.Core.Config
{
    /// <summary>
    /// Business and security limits. Defaults are used when a key is absent.
    /// The desktop app may override them from a settings dictionary (for example LocalSettings).
    /// </summary>
    public sealed class AppSettings
    {
        public int MaxSearchResults { get; private set; }
        public int LockoutThreshold { get; private set; }
        public int LockoutMinutes { get; private set; }
        public int SessionTimeoutMinutes { get; private set; }
        public decimal ApprovalThreshold { get; private set; }
        public decimal MinimumPremium { get; private set; }
        public decimal ReferralCoverageLimit { get; private set; }
        public int ReferralProtectionClass { get; private set; }
        public int ReferralRoofAgeYears { get; private set; }
        public int FraudWindowDays { get; private set; }
        public int FraudSiuThreshold { get; private set; }
        public decimal RatePerThousand { get; private set; }

        public static AppSettings Defaults()
        {
            return FromDictionary(new Dictionary<string, string>());
        }

        public static AppSettings FromDictionary(IDictionary<string, string> values)
        {
            return new AppSettings
            {
                MaxSearchResults = ReadInt(values, "MaxSearchResults", 200, 1, 500),
                LockoutThreshold = ReadInt(values, "LockoutThreshold", 5, 1, 20),
                LockoutMinutes = ReadInt(values, "LockoutMinutes", 15, 1, 1440),
                SessionTimeoutMinutes = ReadInt(values, "SessionTimeoutMinutes", 30, 1, 480),
                ApprovalThreshold = ReadDecimal(values, "ApprovalThreshold", 10000m, 0m, decimal.MaxValue),
                MinimumPremium = ReadDecimal(values, "MinimumPremium", 250m, 0m, decimal.MaxValue),
                ReferralCoverageLimit = ReadDecimal(values, "ReferralCoverageLimit", 1000000m, 0m, decimal.MaxValue),
                ReferralProtectionClass = ReadInt(values, "ReferralProtectionClass", 8, 1, 10),
                ReferralRoofAgeYears = ReadInt(values, "ReferralRoofAgeYears", 25, 0, 100),
                FraudWindowDays = ReadInt(values, "FraudWindowDays", 30, 0, 365),
                FraudSiuThreshold = ReadInt(values, "FraudSiuThreshold", 2, 1, 10),
                RatePerThousand = ReadDecimal(values, "RatePerThousand", 2.50m, 0.01m, 100m)
            };
        }

        private static int ReadInt(IDictionary<string, string> v, string key, int fallback, int min, int max)
        {
            string raw;
            int parsed;
            if (v.TryGetValue(key, out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)
                && parsed >= min && parsed <= max)
            {
                return parsed;
            }
            return fallback;
        }

        private static decimal ReadDecimal(IDictionary<string, string> v, string key, decimal fallback, decimal min, decimal max)
        {
            string raw;
            decimal parsed;
            if (v.TryGetValue(key, out raw) && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed)
                && parsed >= min && parsed <= max)
            {
                return parsed;
            }
            return fallback;
        }
    }
}
