using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI.Xaml.Controls;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Services;

namespace PropertyInsurance.App.Views.Areas
{
    /// <summary>Quote worksheet: pick a customer's property, rate it, and decide referrals.</summary>
    public sealed partial class QuoteArea : Page
    {
        private readonly UiRunner _runner = new UiRunner();
        private List<Property> _properties = new List<Property>();

        public QuoteArea()
        {
            InitializeComponent();
        }

        private Task Run(Func<Task> work)
        {
            return _runner.Run(work, m => MessageText.Text = m);
        }

        private async void LoadProperties_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                MessageText.Text = string.Empty;
                long customerId = UiRunner.ParseId(CustomerIdBox.Text, "customer id");
                var session = App.Services.Current;
                _properties = await Task.Run(() => App.Services.Customers.PropertiesFor(session, customerId));
                PropertyBox.ItemsSource = _properties.Select(p => p.Address + " (" + p.Construction + ", id " + p.Id + ")").ToList();
                if (_properties.Count == 0) MessageText.Text = "This customer has no properties on file.";
                else PropertyBox.SelectedIndex = 0;
            });
        }

        private async void Quote_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                MessageText.Text = string.Empty;
                int index = PropertyBox.SelectedIndex;
                if (index < 0 || index >= _properties.Count) throw new ArgumentException("Load and select a property first.");
                if (EffectivePicker.Date == null) throw new ArgumentException("Choose an effective date.");
                var request = new QuoteRequest
                {
                    CustomerId = _properties[index].CustomerId,
                    PropertyId = _properties[index].Id,
                    CoverageLimit = UiRunner.ParseAmount(CoverageBox.Text, "coverage limit"),
                    EffectiveDate = EffectivePicker.Date.Value.DateTime.Date
                };
                var session = App.Services.Current;
                Policy policy = await Task.Run(() => App.Services.Policies.Quote(session, request));
                ResultText.Text = "Policy " + policy.PolicyNumber + " (id " + policy.Id + ") is " + policy.Status +
                    ". Premium " + policy.Premium.ToString("0.00") + ", coverage " + policy.CoverageLimit.ToString("0.00") +
                    ", term " + policy.EffectiveDate.ToString("yyyy-MM-dd") + " to " + policy.ExpiryDate.ToString("yyyy-MM-dd") + "." +
                    (policy.ReferralRequired ? "\nUnderwriting referral required: " + policy.ReferralReason : "\nReady to bind from the Policies page.");
            });
        }

        private async void Approve_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e) { await Decide(true); }

        private async void Decline_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e) { await Decide(false); }

        private async Task Decide(bool approve)
        {
            await Run(async () =>
            {
                long id = UiRunner.ParseId(ReferralIdBox.Text, "policy id");
                var session = App.Services.Current;
                await Task.Run(() => App.Services.Policies.DecideReferral(session, id, approve));
                MessageText.Text = string.Empty;
                ResultText.Text = approve ? "Referral approved. The policy is QUOTED and can be bound." : "Referral declined.";
            });
        }
    }
}
