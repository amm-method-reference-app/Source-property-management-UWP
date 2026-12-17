using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Rules;

namespace PropertyInsurance.App.Views.Areas
{
    /// <summary>Claims search, first notice of loss, reserve, payment and closure. Rules run in ClaimService.</summary>
    public sealed partial class ClaimsArea : Page
    {
        private readonly UiRunner _runner = new UiRunner();

        public ClaimsArea()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            StatusBox.ItemsSource = new[] { ClaimStatus.Open, ClaimStatus.Closed };
            CauseBox.ItemsSource = ClaimRules.AllowedCauses;
            CauseBox.SelectedIndex = 0;
        }

        private Task Run(Func<Task> work)
        {
            return _runner.Run(work, m => MessageText.Text = m);
        }

        private async void Search_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Refresh();
        }

        private Task Refresh()
        {
            return Run(async () =>
            {
                string status = StatusBox.SelectedItem as string;
                var session = App.Services.Current;
                var rows = await Task.Run(() => App.Services.Claims.Search(session, status, 200));
                ResultsList.ItemsSource = rows.Select(c => c.ClaimNumber + "  " + c.Status + "  reserve " + c.Reserve.ToString("0.00") +
                    "  paid " + c.Paid.ToString("0.00") + "  fraud " + c.FraudScore + (c.SiuReferral ? "  SIU" : string.Empty) + "  id " + c.Id).ToList();
                MessageText.Text = rows.Count == 0 ? "No claims match." : string.Empty;
            });
        }

        private async void File_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                long policyId = UiRunner.ParseId(PolicyIdBox.Text, "policy id");
                if (LossDatePicker.Date == null) throw new ArgumentException("Choose the loss date.");
                DateTime loss = LossDatePicker.Date.Value.DateTime.Date;
                string cause = CauseBox.SelectedItem as string;
                decimal reserve = UiRunner.ParseAmount(ReserveBox.Text, "initial reserve");
                var session = App.Services.Current;
                Claim claim = await Task.Run(() => App.Services.Claims.FileClaim(session, policyId, loss, cause, reserve));
                MessageText.Text = "Claim " + claim.ClaimNumber + " filed (id " + claim.Id + ").";
            });
        }

        private async void Reserve_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Apply((id, amount, session) => App.Services.Claims.SetReserve(session, id, amount), true, "Reserve updated.");
        }

        private async void Pay_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Apply((id, amount, session) => App.Services.Claims.Pay(session, id, amount), true, "Payment recorded.");
        }

        private async void Close_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Apply((id, amount, session) => App.Services.Claims.Close(session, id), false, "Claim closed.");
        }

        private async Task Apply(Action<long, decimal, PropertyInsurance.Core.Security.Session> action, bool needsAmount, string success)
        {
            await Run(async () =>
            {
                long id = UiRunner.ParseId(ClaimIdBox.Text, "claim id");
                decimal amount = needsAmount ? UiRunner.ParseAmount(AmountBox.Text, "amount") : 0m;
                var session = App.Services.Current;
                await Task.Run(() => action(id, amount, session));
                MessageText.Text = success;
            });
        }
    }
}
