using System;
using System.Threading.Tasks;

namespace PropertyInsurance.App.Views
{
    /// <summary>
    /// Shared guard for area pages: blocks double submission and maps exceptions to safe messages.
    /// Validation, authorization and rule errors carry user-readable text; anything else is generic.
    /// </summary>
    public sealed class UiRunner
    {
        private bool _busy;

        public async Task Run(Func<Task> work, Action<string> showMessage)
        {
            if (_busy) return;
            _busy = true;
            try { await work(); }
            catch (ArgumentException ex) { showMessage(ex.Message); }
            catch (InvalidOperationException ex) { showMessage(ex.Message); }
            catch (UnauthorizedAccessException ex) { showMessage(ex.Message); }
            catch (Exception) { showMessage("The operation could not be completed. Check the database status."); }
            finally { _busy = false; }
        }

        public static long ParseId(string text, string what)
        {
            long id;
            if (!long.TryParse(text, out id) || id <= 0) throw new ArgumentException("Enter a numeric " + what + ".");
            return id;
        }

        public static decimal ParseAmount(string text, string what)
        {
            decimal value;
            if (!decimal.TryParse(text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out value))
            {
                throw new ArgumentException("Enter a valid amount for " + what + " (for example 1250.00).");
            }
            return value;
        }
    }
}
