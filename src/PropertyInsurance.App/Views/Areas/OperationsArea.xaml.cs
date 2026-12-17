using System;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using PropertyInsurance.Core.Services;

namespace PropertyInsurance.App.Views.Areas
{
    /// <summary>Batch jobs and CSV reports. The report text shown is exactly what Save writes.</summary>
    public sealed partial class OperationsArea : Page
    {
        private const string PolicyReport = "Policy register";
        private const string ClaimsReport = "Claims register";
        private const string AuditReport = "Audit trail (last 30 days)";

        private readonly UiRunner _runner = new UiRunner();
        private string _lastCsv;

        public OperationsArea()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            ReportBox.ItemsSource = new[] { PolicyReport, ClaimsReport, AuditReport };
            ReportBox.SelectedIndex = 0;
        }

        private Task Run(Func<Task> work)
        {
            return _runner.Run(work, m => MessageText.Text = m);
        }

        private async void Expire_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await RunJob(s => App.Services.Batch.RunExpiration(s));
        }

        private async void Renewal_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await RunJob(s => App.Services.Batch.RunRenewalNotice(s));
        }

        private async void Fraud_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await RunJob(s => App.Services.Batch.RunFraudScoring(s));
        }

        private async void Reserve_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await RunJob(s => App.Services.Batch.RunReserveReview(s));
        }

        private async Task RunJob(Func<PropertyInsurance.Core.Security.Session, BatchResult> job)
        {
            await Run(async () =>
            {
                var session = App.Services.Current;
                BatchResult r = await Task.Run(() => job(session));
                MessageText.Text = r.JobName + (r.Succeeded ? " finished: " : " failed: ") + r.RecordsAffected + " record(s). " + r.Message;
            });
        }

        private async void Report_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                string which = ReportBox.SelectedItem as string;
                string filter = string.IsNullOrWhiteSpace(FilterBox.Text) ? null : FilterBox.Text.Trim();
                var session = App.Services.Current;
                string csv = await Task.Run(() =>
                {
                    switch (which)
                    {
                        case PolicyReport: return App.Services.Reports.PolicyRegister(session, filter);
                        case ClaimsReport: return App.Services.Reports.ClaimsRegister(session, filter);
                        case AuditReport:
                            DateTime now = App.Services.Clock.UtcNow;
                            return App.Services.Reports.AuditTrail(session, now.AddDays(-30), now, filter);
                        default: throw new ArgumentException("Choose a report.");
                    }
                });
                _lastCsv = csv;
                OutputBox.Text = csv;
                MessageText.Text = string.Empty;
            });
        }

        private async void Save_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                if (string.IsNullOrEmpty(_lastCsv)) throw new ArgumentException("Generate a report first.");
                var picker = new FileSavePicker();
                picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
                picker.FileTypeChoices.Add("CSV file", new System.Collections.Generic.List<string> { ".csv" });
                picker.SuggestedFileName = "report";
                StorageFile file = await picker.PickSaveFileAsync();
                if (file == null) return; // user cancelled
                await FileIO.WriteTextAsync(file, _lastCsv);
                MessageText.Text = "Saved " + file.Name + ".";
            });
        }
    }
}
