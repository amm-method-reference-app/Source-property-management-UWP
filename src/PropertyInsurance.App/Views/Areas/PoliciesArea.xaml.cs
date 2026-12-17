using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.App.Views.Areas
{
    /// <summary>Policy search and lifecycle actions. Every action is authorized again in PolicyService.</summary>
    public sealed partial class PoliciesArea : Page
    {
        private bool _busy;

        public PoliciesArea()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            StatusBox.ItemsSource = new[] { PolicyStatus.Quoted, PolicyStatus.Referred, PolicyStatus.Active,
                PolicyStatus.Cancelled, PolicyStatus.Expired, PolicyStatus.Declined };
        }

        private async void Search_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                string number = NumberBox.Text;
                string status = StatusBox.SelectedItem as string;
                var session = App.Services.Current;
                var rows = await Task.Run(() => App.Services.Policies.Search(session, status, number, 200));
                ResultsList.ItemsSource = rows.Select(p => p.PolicyNumber + "  " + p.Status + "  premium " + p.Premium.ToString("0.00") + "  id " + p.Id).ToList();
                MessageText.Text = rows.Count == 0 ? "No policies match." : string.Empty;
            });
        }

        private async void Bind_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await ApplyToSelected((id, session) => App.Services.Policies.Bind(session, id), "Policy bound.");
        }

        private async void Cancel_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await ApplyToSelected((id, session) => App.Services.Policies.Cancel(session, id), "Policy cancelled.");
        }

        private async void Reinstate_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await ApplyToSelected((id, session) => App.Services.Policies.Reinstate(session, id), "Policy reinstated.");
        }

        private async Task ApplyToSelected(Action<long, Session> action, string success)
        {
            await Run(async () =>
            {
                long id;
                if (!long.TryParse(PolicyIdBox.Text, out id)) throw new ArgumentException("Enter a numeric policy id.");
                var session = App.Services.Current;
                await Task.Run(() => action(id, session));
                MessageText.Text = success;
            });
        }

        private async Task Run(Func<Task> work)
        {
            if (_busy) return;
            _busy = true;
            try { await work(); }
            catch (ArgumentException ex) { MessageText.Text = ex.Message; }
            catch (InvalidOperationException ex) { MessageText.Text = ex.Message; }
            catch (UnauthorizedAccessException ex) { MessageText.Text = ex.Message; }
            catch (Exception) { MessageText.Text = "The operation could not be completed. Check the database status."; }
            finally { _busy = false; }
        }
    }
}
