using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using PropertyInsurance.Core.Security;
using PropertyInsurance.Core.Services;

namespace PropertyInsurance.App.Views.Areas
{
    /// <summary>Password change, user maintenance and the guarded demo reset.</summary>
    public sealed partial class AdminArea : Page
    {
        private readonly UiRunner _runner = new UiRunner();

        public AdminArea()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            RoleBox.ItemsSource = new[] { Authorization.Admin, Authorization.Underwriter, Authorization.Agent, Authorization.Claims, Authorization.Billing };
            RoleBox.SelectedIndex = 2;
        }

        private Task Run(Func<Task> work)
        {
            return _runner.Run(work, m => MessageText.Text = m);
        }

        private async void ChangePwd_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                string current = CurrentPwdBox.Password;
                string next = NewPwdBox.Password;
                var session = App.Services.Current;
                await Task.Run(() => App.Services.Auth.ChangePassword(session, current, next));
                CurrentPwdBox.Password = string.Empty;
                NewPwdBox.Password = string.Empty;
                MessageText.Text = "Password changed.";
            });
        }

        private async void CreateUser_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                string name = NewUserBox.Text, full = NewFullNameBox.Text, role = RoleBox.SelectedItem as string, pwd = NewUserPwdBox.Password;
                var session = App.Services.Current;
                await Task.Run(() => App.Services.Auth.CreateUser(session, name, full, role, pwd));
                NewUserPwdBox.Password = string.Empty;
                MessageText.Text = "User created.";
            });
            await ShowUsers();
        }

        private async void ListUsers_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await ShowUsers();
        }

        private Task ShowUsers()
        {
            return Run(async () =>
            {
                var session = App.Services.Current;
                var users = await Task.Run(() => App.Services.Auth.ListUsers(session));
                UsersList.ItemsSource = users.Select(u => u.UserName + "  " + u.Role + (u.IsActive ? string.Empty : "  (inactive)") +
                    (u.LockedUntilUtc.HasValue && u.LockedUntilUtc.Value > App.Services.Clock.UtcNow ? "  LOCKED" : string.Empty)).ToList();
            });
        }

        private async void Reset_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await Run(async () =>
            {
                string phrase = PhraseBox.Text;
                var session = App.Services.Current;
                await Task.Run(() => DemoResetService.Reset(App.Services.Db, session, phrase));
                // All users are gone, so the session no longer maps to a user. Return to the login page.
                App.Services.Current = null;
                var frame = Window.Current.Content as Frame;
                if (frame != null) frame.Navigate(typeof(LoginPage));
            });
        }
    }
}
