using System;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using PropertyInsurance.App.Views.Areas;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.App.Views
{
    /// <summary>Shell with role-filtered navigation. Each area still enforces permissions in its service call.</summary>
    public sealed partial class MainPage : Page
    {
        public MainPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            var session = App.Services.Current;
            if (session == null || !App.Services.Auth.IsSessionValid(session))
            {
                App.Services.Current = null;
                Frame.Navigate(typeof(LoginPage));
                return;
            }
            StatusText.Text = "Signed in as " + session.UserName + " (" + session.Role + ")";
            BuildNavigation(session.Role);
            NavList.SelectedIndex = 0;
        }

        // Menus are a convenience only; services re-check every permission.
        private void BuildNavigation(string role)
        {
            NavList.Items.Clear();
            Add("Customers", "customers", Authorization.IsAllowed(role, Permission.CustomerWrite) || Authorization.IsAllowed(role, Permission.ReportExport));
            Add("Quotes", "quotes", Authorization.IsAllowed(role, Permission.PolicyQuote));
            Add("Policies", "policies", Authorization.IsAllowed(role, Permission.ReportExport));
            Add("Claims", "claims", Authorization.IsAllowed(role, Permission.ClaimFile) || Authorization.IsAllowed(role, Permission.ReportExport));
            Add("Reports and jobs", "ops", Authorization.IsAllowed(role, Permission.ReportExport) || Authorization.IsAllowed(role, Permission.BatchRun));
            Add("Account and admin", "admin", true);
        }

        private void Add(string title, string tag, bool allowed)
        {
            if (allowed) NavList.Items.Add(new ListViewItem { Content = title, Tag = tag });
        }

        private void NavList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var item = NavList.SelectedItem as ListViewItem;
            if (item == null) return;
            switch (item.Tag as string)
            {
                case "customers": ContentFrame.Navigate(typeof(CustomersArea)); break;
                case "quotes": ContentFrame.Navigate(typeof(QuoteArea)); break;
                case "policies": ContentFrame.Navigate(typeof(PoliciesArea)); break;
                case "claims": ContentFrame.Navigate(typeof(ClaimsArea)); break;
                case "ops": ContentFrame.Navigate(typeof(OperationsArea)); break;
                case "admin": ContentFrame.Navigate(typeof(AdminArea)); break;
            }
        }

        private void SignOut_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            var session = App.Services.Current;
            App.Services.Auth.Logout(session);
            App.Services.Current = null;
            Frame.Navigate(typeof(LoginPage));
        }
    }
}
