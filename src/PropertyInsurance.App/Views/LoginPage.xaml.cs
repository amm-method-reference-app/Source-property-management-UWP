using System;
using System.Threading.Tasks;
using Windows.System;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace PropertyInsurance.App.Views
{
    public sealed partial class LoginPage : Page
    {
        private bool _busy;

        public LoginPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            if (App.Services.StartupError != null)
            {
                MessageText.Text = "Database unavailable: " + App.Services.StartupError;
                SignInButton.IsEnabled = false;
                return;
            }
            RefreshSetupPanel();
        }

        /// <summary>Shows the first-run seed panel only when the labeled demo database has no users.</summary>
        private void RefreshSetupPanel()
        {
            try
            {
                bool empty = App.Services.Db.CountRows("app_user") == 0;
                SetupPanel.Visibility = empty ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
                if (empty) MessageText.Text = "No users exist yet. Use first-run setup below.";
            }
            catch (Exception)
            {
                SetupPanel.Visibility = Windows.UI.Xaml.Visibility.Collapsed;
            }
        }

        private async void Seed_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            if (_busy) return;
            _busy = true;
            SeedButton.IsEnabled = false;
            try
            {
                string adminPwd = SeedAdminPwdBox.Password, demoPwd = SeedDemoPwdBox.Password;
                if (adminPwd.Length < 10 || demoPwd.Length < 10) { MessageText.Text = "Both passwords must be at least 10 characters."; return; }
                var seeder = new PropertyInsurance.Core.Services.DemoSeeder(App.Services.Db, App.Services.Settings, App.Services.Clock);
                var report = await Task.Run(() => seeder.Seed(adminPwd, demoPwd));
                SeedAdminPwdBox.Password = string.Empty;
                SeedDemoPwdBox.Password = string.Empty;
                SetupPanel.Visibility = Windows.UI.Xaml.Visibility.Collapsed;
                MessageText.Text = "Created " + report.Users + " users, " + report.Customers + " customers, " + report.Policies +
                    " policies, " + report.Claims + " claims, " + report.Payments + " payments. Sign in as demo.admin.";
            }
            catch (ArgumentException ex) { MessageText.Text = ex.Message; }
            catch (InvalidOperationException ex) { MessageText.Text = ex.Message; }
            catch (Exception) { MessageText.Text = "Setup could not be completed. Check the database status."; }
            finally { _busy = false; SeedButton.IsEnabled = true; }
        }

        private void PasswordBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter) SignIn_Click(sender, e);
        }

        private async void SignIn_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            // Duplicate-submission guard: ignore clicks while a sign-in is in flight.
            if (_busy) return;
            _busy = true;
            SignInButton.IsEnabled = false;
            MessageText.Text = string.Empty;
            try
            {
                string user = UserNameBox.Text;
                string pwd = PasswordBox.Password;
                // Database work runs off the UI thread so the window stays responsive.
                var session = await Task.Run(() => App.Services.Auth.Login(user, pwd));
                App.Services.Current = session;
                Frame.Navigate(typeof(MainPage));
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageText.Text = ex.Message;
            }
            catch (Exception)
            {
                MessageText.Text = "Sign-in could not be completed. Check the database status and try again.";
            }
            finally
            {
                _busy = false;
                SignInButton.IsEnabled = App.Services.StartupError == null;
                PasswordBox.Password = string.Empty;
            }
        }
    }
}
