using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Rules;

namespace PropertyInsurance.Tests
{
    [TestClass]
    public class RuleTests
    {
        private static Property Prop(string construction, int protection, int roof)
        {
            return new Property { Construction = construction, ProtectionClass = protection, RoofAgeYears = roof };
        }

        [TestMethod]
        public void Rate_MasonryClass5NewRoof_UsesBaseRate()
        {
            AppSettings s = AppSettings.Defaults();
            PremiumResult r = PolicyRules.Rate(100000m, Prop("MASONRY", 5, 2), s);
            // 100 * 2.50 * 1.00 * 1.00 * 1.00 = 250.00, equal to the minimum premium
            Assert.AreEqual(250.00m, r.Premium);
            Assert.IsFalse(r.ReferralRequired);
        }

        [TestMethod]
        public void Rate_FrameWithOldRoofAndHighProtection_AppliesEveryFactor()
        {
            AppSettings s = AppSettings.Defaults();
            PremiumResult r = PolicyRules.Rate(400000m, Prop("FRAME", 9, 30), s);
            // 400 * 2.50 * 1.20 * 1.35 * 1.10 = 1782.00
            Assert.AreEqual(1782.00m, r.Premium);
            Assert.IsTrue(r.ReferralRequired);
            StringAssert.Contains(r.ReferralReason, "protection class");
            StringAssert.Contains(r.ReferralReason, "roof");
        }

        [TestMethod]
        public void Rate_CoverageAboveReferralLimit_IsReferred()
        {
            PremiumResult r = PolicyRules.Rate(1500000m, Prop("FIRE_RESISTIVE", 2, 1), AppSettings.Defaults());
            Assert.IsTrue(r.ReferralRequired);
            StringAssert.Contains(r.ReferralReason, "coverage");
        }

        [TestMethod]
        public void Rate_UnknownConstruction_Throws()
        {
            try
            {
                PolicyRules.Rate(100000m, Prop("ADOBE", 5, 2), AppSettings.Defaults());
                Assert.Fail("Expected ArgumentException.");
            }
            catch (ArgumentException)
            {
            }
        }

        [TestMethod]
        public void Rate_NonPositiveCoverage_Throws()
        {
            try
            {
                PolicyRules.Rate(0m, Prop("MASONRY", 5, 2), AppSettings.Defaults());
                Assert.Fail("Expected ArgumentOutOfRangeException.");
            }
            catch (ArgumentOutOfRangeException)
            {
            }
        }

        [TestMethod]
        public void Transitions_AllowedAndDenied()
        {
            Assert.IsTrue(PolicyRules.CanTransition(PolicyStatus.Quoted, PolicyStatus.Active));
            Assert.IsTrue(PolicyRules.CanTransition(PolicyStatus.Referred, PolicyStatus.Quoted));
            Assert.IsFalse(PolicyRules.CanTransition(PolicyStatus.Referred, PolicyStatus.Active));
            Assert.IsFalse(PolicyRules.CanTransition(PolicyStatus.Expired, PolicyStatus.Active));
            Assert.IsFalse(PolicyRules.CanTransition(PolicyStatus.Declined, PolicyStatus.Quoted));
        }

        [TestMethod]
        public void ComputeExpiry_IsTwelveMonthsLater()
        {
            Assert.AreEqual(new DateTime(2017, 3, 1), PolicyRules.ComputeExpiry(new DateTime(2016, 3, 1)));
        }

        [TestMethod]
        public void Payment_ExceedingOutstanding_Rejected()
        {
            var claim = new Claim { Status = ClaimStatus.Open, Reserve = 1000m, Paid = 600m };
            try
            {
                ClaimRules.ValidatePayment(500m, claim, AppSettings.Defaults(), "CLAIMS");
                Assert.Fail("Expected InvalidOperationException.");
            }
            catch (InvalidOperationException)
            {
            }
        }

        [TestMethod]
        public void Payment_AboveApprovalThreshold_NeedsAdmin()
        {
            var claim = new Claim { Status = ClaimStatus.Open, Reserve = 50000m, Paid = 0m };
            try
            {
                ClaimRules.ValidatePayment(20000m, claim, AppSettings.Defaults(), "CLAIMS");
                Assert.Fail("Expected InvalidOperationException.");
            }
            catch (InvalidOperationException)
            {
            }
            ClaimRules.ValidatePayment(20000m, claim, AppSettings.Defaults(), "ADMIN");
        }

        [TestMethod]
        public void Payment_NonPositive_Rejected()
        {
            var claim = new Claim { Status = ClaimStatus.Open, Reserve = 100m, Paid = 0m };
            try
            {
                ClaimRules.ValidatePayment(0m, claim, AppSettings.Defaults(), "ADMIN");
                Assert.Fail("Expected ArgumentException.");
            }
            catch (ArgumentException)
            {
            }
        }

        [TestMethod]
        public void Close_WithOutstandingReserve_Rejected()
        {
            var claim = new Claim { Status = ClaimStatus.Open, Reserve = 100m, Paid = 40m };
            try
            {
                ClaimRules.ValidateClose(claim);
                Assert.Fail("Expected InvalidOperationException.");
            }
            catch (InvalidOperationException)
            {
            }
        }

        [TestMethod]
        public void FraudScore_EarlyLossRepeatClaims_ReachesSiu()
        {
            var policy = new Policy { EffectiveDate = new DateTime(2016, 1, 1) };
            AppSettings s = AppSettings.Defaults();
            int score = ClaimRules.ScoreFraud(new DateTime(2016, 1, 10), policy, 2, s);
            Assert.AreEqual(4, score);
            Assert.IsTrue(ClaimRules.NeedsSiu(score, s));
        }

        [TestMethod]
        public void Validation_CustomerUnder18_Rejected()
        {
            var today = new DateTime(2016, 6, 1);
            var c = new Customer { FirstName = "A", LastName = "B", DateOfBirth = new DateTime(2005, 1, 1), PostalCode = "A1A 1A1" };
            StringAssert.Contains(Validation.ValidateCustomer(c, today), "18");
        }

        [TestMethod]
        public void Validation_ParseMoney_RejectsThreeDecimals()
        {
            try
            {
                Validation.ParseMoney("10.005", "Amount");
                Assert.Fail("Expected FormatException.");
            }
            catch (FormatException)
            {
            }
            Assert.AreEqual(10.25m, Validation.ParseMoney("10.25", "Amount"));
        }

        [TestMethod]
        public void Settings_InvalidValue_FallsBackToDefault()
        {
            var values = new System.Collections.Generic.Dictionary<string, string> { { "LockoutThreshold", "999" } };
            Assert.AreEqual(5, AppSettings.FromDictionary(values).LockoutThreshold);
        }
    }
}
