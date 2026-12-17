using System;
using System.Text.RegularExpressions;
using PropertyInsurance.Core.Domain;

namespace PropertyInsurance.Core.Rules
{
    /// <summary>Input validation shared by services and tests. Returns null when valid, else a user-safe message.</summary>
    public static class Validation
    {
        private static readonly Regex PostalPattern = new Regex(@"^[A-Za-z0-9][A-Za-z0-9 \-]{2,9}$", RegexOptions.Compiled);
        private static readonly Regex EmailPattern = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
        private static readonly Regex PolicyNumberPattern = new Regex(@"^[A-Z0-9\-]{4,20}$", RegexOptions.Compiled);

        public static string ValidateCustomer(Customer c, DateTime today)
        {
            if (c == null) return "Customer is required.";
            if (string.IsNullOrWhiteSpace(c.FirstName) || c.FirstName.Trim().Length > 60) return "First name is required (max 60 characters).";
            if (string.IsNullOrWhiteSpace(c.LastName) || c.LastName.Trim().Length > 60) return "Last name is required (max 60 characters).";
            if (c.DateOfBirth.Year < 1900 || c.DateOfBirth.Date > today.AddYears(-18).Date) return "Customer must be at least 18 years old.";
            if (string.IsNullOrWhiteSpace(c.PostalCode) || !PostalPattern.IsMatch(c.PostalCode.Trim())) return "Postal code is invalid.";
            if (!string.IsNullOrWhiteSpace(c.Email) && !EmailPattern.IsMatch(c.Email.Trim())) return "Email address is invalid.";
            return null;
        }

        public static string ValidateProperty(Property p)
        {
            if (p == null) return "Property is required.";
            if (string.IsNullOrWhiteSpace(p.Address) || p.Address.Trim().Length > 120) return "Address is required (max 120 characters).";
            if (string.IsNullOrWhiteSpace(p.PostalCode) || !PostalPattern.IsMatch(p.PostalCode.Trim())) return "Property postal code is invalid.";
            if (!PolicyRules.IsKnownConstruction(p.Construction)) return "Construction must be FRAME, MASONRY or FIRE_RESISTIVE.";
            if (p.ProtectionClass < 1 || p.ProtectionClass > 10) return "Protection class must be between 1 and 10.";
            if (p.RoofAgeYears < 0 || p.RoofAgeYears > 100) return "Roof age must be between 0 and 100 years.";
            return null;
        }

        public static string CoverageLimit(decimal limit)
        {
            if (limit < 10000m || limit > 5000000m) return "Coverage limit must be between 10,000 and 5,000,000.";
            return null;
        }

        public static string PolicyNumber(string number)
        {
            if (number == null || !PolicyNumberPattern.IsMatch(number)) return "Policy number is invalid.";
            return null;
        }

        /// <summary>Parses a money entry with at most two decimals. Throws FormatException with a user message.</summary>
        public static decimal ParseMoney(string text, string fieldName)
        {
            decimal value;
            if (string.IsNullOrWhiteSpace(text) || !decimal.TryParse(text.Trim(), System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out value))
            {
                throw new FormatException(fieldName + " must be a number.");
            }
            if (decimal.Round(value, 2) != value) throw new FormatException(fieldName + " allows at most two decimal places.");
            return value;
        }
    }
}
