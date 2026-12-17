using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PropertyInsurance.Core.Reporting;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Tests
{
    [TestClass]
    public class SecurityAndReportTests
    {
        [TestMethod]
        public void PasswordHash_VerifiesCorrectPasswordOnly()
        {
            string stored = PasswordHasher.Hash("correct horse battery");
            Assert.IsTrue(PasswordHasher.Verify("correct horse battery", stored));
            Assert.IsFalse(PasswordHasher.Verify("wrong password", stored));
        }

        [TestMethod]
        public void PasswordHash_SaltIsRandomPerHash()
        {
            string a = PasswordHasher.Hash("same password 1");
            string b = PasswordHasher.Hash("same password 1");
            Assert.AreNotEqual(a, b);
        }

        [TestMethod]
        public void PasswordHash_MalformedStoredValue_DoesNotVerify()
        {
            Assert.IsFalse(PasswordHasher.Verify("anything", "not-a-hash"));
            Assert.IsFalse(PasswordHasher.Verify("anything", "PBKDF2-SHA1$10$abc$def"));
        }

        [TestMethod]
        public void Authorization_AgentCannotPay()
        {
            var s = new Session("agent1", Authorization.Agent, DateTime.UtcNow);
            try
            {
                Authorization.Require(s, Permission.ClaimPay);
                Assert.Fail("Expected UnauthorizedAccessException.");
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        [TestMethod]
        public void Authorization_AdminHasEveryPermission()
        {
            foreach (Permission p in Enum.GetValues(typeof(Permission)))
            {
                Assert.IsTrue(Authorization.IsAllowed(Authorization.Admin, p), p.ToString());
            }
        }

        [TestMethod]
        public void Session_ExpiresAfterTimeout()
        {
            DateTime start = new DateTime(2016, 1, 1, 9, 0, 0, DateTimeKind.Utc);
            var s = new Session("u", Authorization.Agent, start);
            Assert.IsFalse(s.IsExpired(start.AddMinutes(29), 30));
            Assert.IsTrue(s.IsExpired(start.AddMinutes(31), 30));
        }

        [TestMethod]
        public void Csv_EscapesCommasQuotesAndNewlines()
        {
            Assert.AreEqual("\"a,b\"", CsvWriter.Escape("a,b"));
            Assert.AreEqual("\"say \"\"hi\"\"\"", CsvWriter.Escape("say \"hi\""));
            Assert.AreEqual("\"line1\nline2\"", CsvWriter.Escape("line1\nline2"));
        }

        [TestMethod]
        public void Csv_DefusesFormulaPrefix()
        {
            // The defused value is one character longer than the input, so it is also quoted.
            Assert.AreEqual("\"'=SUM(A1)\"", CsvWriter.Escape("=SUM(A1)"));
            Assert.AreEqual("\"'@cmd\"", CsvWriter.Escape("@cmd"));
        }

        [TestMethod]
        public void Csv_NullBecomesEmpty()
        {
            Assert.AreEqual(string.Empty, CsvWriter.Escape(null));
        }
    }
}
