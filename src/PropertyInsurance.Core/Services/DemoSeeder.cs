using System;
using System.Collections.Generic;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Rules;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Core.Services
{
    public sealed class SeedReport
    {
        public int Users { get; set; }
        public int Customers { get; set; }
        public int Properties { get; set; }
        public int Policies { get; set; }
        public int Claims { get; set; }
        public int Payments { get; set; }
    }

    /// <summary>
    /// Deterministic synthetic data. Refuses any database that is not labeled as the demo database
    /// or that already holds customers or users. Demo passwords come from the caller, never from source.
    /// </summary>
    public sealed class DemoSeeder
    {
        private static readonly string[] FirstNames = { "Asha", "Ben", "Carla", "Dev", "Elena", "Farid", "Grace", "Hiro", "Ines", "Jonah" };
        private static readonly string[] LastNames = { "Alvarez", "Bose", "Chen", "Dalton", "Ekwueme", "Fischer", "Gupta", "Haddad", "Iyer", "Jensen" };
        private static readonly string[] Streets = { "Oak", "Cedar", "Harbor", "Maple", "Pine", "Willow" };
        private static readonly string[] Postals = { "A1A 1A1", "B2B 2B2", "C3C 3C3", "D4D 4D4" };
        private static readonly string[] Constructions = { "FRAME", "MASONRY", "FIRE_RESISTIVE" };
        private static readonly string[] Causes = { "FIRE", "WATER", "THEFT", "WIND", "OTHER" };

        private readonly Database _db;
        private readonly AppSettings _settings;
        private readonly IClock _clock;

        public DemoSeeder(Database db, AppSettings settings, IClock clock)
        {
            _db = db;
            _settings = settings;
            _clock = clock;
        }

        public SeedReport Seed(string adminPassword, string demoPassword)
        {
            if (!_db.IsLabeledDemoDatabase()) throw new InvalidOperationException("Refusing to seed: the file is not the labeled demo database.");
            if (_db.CountRows("customer") > 0 || _db.CountRows("app_user") > 0)
            {
                throw new InvalidOperationException("Refusing to seed: the demo database already contains data. Reset it first.");
            }
            if (string.IsNullOrEmpty(adminPassword) || string.IsNullOrEmpty(demoPassword)) throw new ArgumentException("Demo passwords are required.");

            var report = new SeedReport();
            var users = new UserRepository();
            var customers = new CustomerRepository();
            var properties = new PropertyRepository();
            var policies = new PolicyRepository();
            var claims = new ClaimRepository();
            var payments = new PaymentRepository();
            var rng = new Random(20160101); // fixed seed so the data is reproducible
            DateTime now = _clock.UtcNow;

            using (var uow = new UnitOfWork(_db, writable: true))
            {
                string[] roles = { Authorization.Admin, Authorization.Underwriter, Authorization.Agent, Authorization.Claims, Authorization.Billing };
                for (int i = 0; i < 10; i++)
                {
                    string role = roles[i % roles.Length];
                    string name = "demo." + role.ToLowerInvariant() + (i < roles.Length ? string.Empty : "2");
                    string pwd = role == Authorization.Admin && i == 0 ? adminPassword : demoPassword;
                    users.Insert(uow, name, "Demo " + role + " user", role, PasswordHasher.Hash(pwd), now);
                    report.Users++;
                }

                for (int c = 0; c < 120; c++)
                {
                    var customer = new Customer
                    {
                        FirstName = FirstNames[c % FirstNames.Length],
                        LastName = LastNames[(c / FirstNames.Length) % LastNames.Length] + (c >= 100 ? " " + (c / 100) : string.Empty),
                        DateOfBirth = new DateTime(1955 + rng.Next(0, 45), 1 + rng.Next(0, 12), 1 + rng.Next(0, 27)),
                        PostalCode = Postals[c % Postals.Length],
                        Email = "customer" + (c + 1).ToString("D3") + "@example.invalid"
                    };
                    long customerId = customers.Insert(uow, customer, now);
                    report.Customers++;

                    long propertyId = properties.Insert(uow, new Property
                    {
                        CustomerId = customerId,
                        Address = (100 + c) + " " + Streets[c % Streets.Length] + " Street",
                        PostalCode = customer.PostalCode,
                        Construction = Constructions[c % Constructions.Length],
                        ProtectionClass = 1 + (c % 10),
                        RoofAgeYears = (c * 7) % 40
                    });
                    report.Properties++;

                    AddPolicy(uow, policies, claims, payments, rng, customerId, propertyId, c, report, now);
                }

                // Second policy on the first 30 customers' properties, so the seed reaches 150 policies.
                // Customer and property IDs match here because they are inserted in the same order (1..120).
                for (int c = 0; report.Policies < 150; c++)
                {
                    long id = c + 1;
                    AddPolicy(uow, policies, claims, payments, rng, id, id, c + 3, report, now);
                }

                uow.Commit();
            }
            return report;
        }

        private void AddPolicy(UnitOfWork uow, PolicyRepository policies, ClaimRepository claims, PaymentRepository payments,
            Random rng, long customerId, long propertyId, int index, SeedReport report, DateTime now)
        {
            var property = new PropertyRepository().Get(uow, propertyId);
            decimal limit = 100000m + (index % 8) * 50000m;
            PremiumResult rated = PolicyRules.Rate(limit, property, _settings);
            DateTime today = _clock.Today;
            // Effective dates fall in the last 300 days so policies are ACTIVE and their terms run past today.
            DateTime effective = today.AddDays(-(index % 300));

            long policyId = policies.Insert(uow, new Policy
            {
                CustomerId = customerId,
                PropertyId = propertyId,
                CoverageLimit = limit,
                Premium = rated.Premium,
                EffectiveDate = effective,
                ExpiryDate = PolicyRules.ComputeExpiry(effective),
                Status = rated.ReferralRequired ? PolicyStatus.Referred : PolicyStatus.Active,
                ReferralRequired = rated.ReferralRequired,
                ReferralReason = rated.ReferralReason
            });
            report.Policies++;

            // Premium receipts for about a third of active policies, so the billing views have data.
            if (index % 3 == 0 && !rated.ReferralRequired)
            {
                payments.Insert(uow, new Payment
                {
                    PolicyId = policyId,
                    Kind = PaymentKind.Premium,
                    Amount = rated.Premium,
                    CreatedBy = "seed"
                }, now);
                report.Payments++;
            }

            // Roughly one in four policies gets a claim, so the claim screens have data.
            if (index % 4 == 1 && !rated.ReferralRequired)
            {
                decimal reserve = 5000m + rng.Next(0, 40) * 500m;
                decimal paid = index % 8 == 1 ? Math.Round(reserve / 2m, 2) : 0m;
                long claimId = claims.Insert(uow, new Claim
                {
                    PolicyId = policyId,
                    // A loss must be on or after effective date and not in the future.
                    LossDate = effective.AddDays(Math.Min(30 + (index % 90), Math.Max(0, (today - effective).Days))),
                    ReportedUtc = now,
                    Cause = Causes[index % Causes.Length],
                    Status = ClaimStatus.Open,
                    Reserve = reserve,
                    Paid = paid,
                    FraudScore = 0,
                    SiuReferral = false
                });
                report.Claims++;
                if (paid > 0m)
                {
                    payments.Insert(uow, new Payment
                    {
                        PolicyId = policyId,
                        ClaimId = claimId,
                        Kind = PaymentKind.Claim,
                        Amount = paid,
                        CreatedBy = "seed"
                    }, now);
                    report.Payments++;
                }
            }
        }

    }
}
