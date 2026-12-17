using System;
using System.IO;
using Windows.Storage;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Reporting;
using PropertyInsurance.Core.Security;
using PropertyInsurance.Core.Services;

namespace PropertyInsurance.App
{
    /// <summary>
    /// Composition root. Builds the services once and holds the signed-in session. Uses the app's local
    /// folder for the demo database and reads settings from LocalSettings with the core defaults as fallback.
    /// </summary>
    public sealed class AppServices
    {
        public const string DatabaseFileName = "property-insurance-demo.db";

        public AppServices()
        {
            Settings = LoadSettings();
            Clock = new SystemClock();
            Db = new Database(Path.Combine(ApplicationData.Current.LocalFolder.Path, DatabaseFileName));
            Auth = new AuthService(Db, Clock, Settings);
            Customers = new CustomerService(Db, Clock, Settings);
            Policies = new PolicyService(Db, Clock, Settings);
            Claims = new ClaimService(Db, Clock, Settings);
            Batch = new BatchService(Db, Clock, Settings);
            Reports = new ReportService(Db, Clock, Settings);
        }

        public AppSettings Settings { get; private set; }
        public IClock Clock { get; private set; }
        public Database Db { get; private set; }
        public AuthService Auth { get; private set; }
        public CustomerService Customers { get; private set; }
        public PolicyService Policies { get; private set; }
        public ClaimService Claims { get; private set; }
        public BatchService Batch { get; private set; }
        public ReportService Reports { get; private set; }

        /// <summary>The signed-in user for this window. Null means nobody is signed in.</summary>
        public Session Current { get; set; }

        /// <summary>Set when the database could not be opened or initialized. Shown on the login page.</summary>
        public string StartupError { get; set; }

        private static AppSettings LoadSettings()
        {
            var values = new System.Collections.Generic.Dictionary<string, string>();
            var local = ApplicationData.Current.LocalSettings.Values;
            foreach (var pair in local)
            {
                if (pair.Value != null) values[pair.Key] = pair.Value.ToString();
            }
            return AppSettings.FromDictionary(values);
        }
    }
}
