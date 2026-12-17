using System;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace PropertyInsurance.App
{
    /// <summary>Application entry. Initializes the demo database schema (idempotent) and opens the login page.</summary>
    sealed partial class App : Application
    {
        public static AppServices Services { get; private set; }

        public App()
        {
            InitializeComponent();
            Suspending += OnSuspending;
            UnhandledException += OnUnhandledException;
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            Frame rootFrame = Window.Current.Content as Frame;
            if (rootFrame == null)
            {
                rootFrame = new Frame();
                rootFrame.NavigationFailed += OnNavigationFailed;
                Window.Current.Content = rootFrame;
            }

            if (rootFrame.Content == null)
            {
                Services = new AppServices();
                try
                {
                    Services.Db.Initialize();
                }
                catch (Exception ex)
                {
                    // Show the failure on the login page rather than crashing; the page explains the fix.
                    Services.StartupError = ex.Message;
                }
                rootFrame.Navigate(typeof(Views.LoginPage), e.Arguments);
            }
            Window.Current.Activate();
        }

        private void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            throw new Exception("Failed to load page " + e.SourcePageType.FullName);
        }

        private void OnSuspending(object sender, SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            if (Services != null) Services.Current = null; // sign out on suspend
            deferral.Complete();
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            e.Handled = true; // the UI shows safe messages; details are not written to screen
        }
    }
}
