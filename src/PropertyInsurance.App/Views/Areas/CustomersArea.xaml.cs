using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.System;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using PropertyInsurance.Core.Domain;

namespace PropertyInsurance.App.Views.Areas
{
    /// <summary>Customer search and create. Business rules and duplicate checks live in CustomerService.</summary>
    public sealed partial class CustomersArea : Page
    {
        private bool _busy;

        public CustomersArea()
        {
            InitializeComponent();
        }

        private void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter) Search_Click(sender, null);
        }

        private async void Search_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await RunBusy(async () =>
            {
                string text = SearchBox.Text;
                var session = App.Services.Current;
                List<Customer> rows = await Task.Run(() => App.Services.Customers.Search(session, text));
                ResultsList.ItemsSource = rows.Select(c => c.LastName + ", " + c.FirstName + "  (" + c.PostalCode + ")  id " + c.Id).ToList();
                MessageText.Text = rows.Count == 0 ? "No customers match. Try a shorter search." : string.Empty;
            });
        }

        private async void Add_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
        {
            await RunBusy(async () =>
            {
                var c = new Customer
                {
                    FirstName = FirstNameBox.Text,
                    LastName = LastNameBox.Text,
                    DateOfBirth = DobPicker.Date.HasValue ? DobPicker.Date.Value.Date : DateTime.MinValue,
                    PostalCode = PostalBox.Text,
                    Email = EmailBox.Text
                };
                var session = App.Services.Current;
                long id = await Task.Run(() => App.Services.Customers.CreateCustomer(session, c, allowDuplicate: false));
                MessageText.Text = "Customer saved as id " + id + ".";
            });
        }

        /// <summary>Disables the trigger and reports errors without exposing internals. Prevents double submission.</summary>
        private async Task RunBusy(Func<Task> work)
        {
            if (_busy) return;
            _busy = true;
            try
            {
                await work();
            }
            catch (ArgumentException ex)
            {
                MessageText.Text = ex.Message;
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageText.Text = ex.Message;
            }
            catch (Exception)
            {
                MessageText.Text = "The operation could not be completed. Check the database status.";
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
