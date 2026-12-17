using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PropertyInsurance.Core.Reporting
{
    /// <summary>RFC 4180 CSV: quote fields with comma, quote, CR or LF; double embedded quotes; defuse spreadsheet formulas.</summary>
    public static class CsvWriter
    {
        public static string Escape(string field)
        {
            if (field == null) return string.Empty;
            string value = field;
            // Formula injection guard: a leading =, +, -, @, tab or CR would be evaluated by spreadsheets.
            if (value.Length > 0 && (value[0] == '=' || value[0] == '+' || value[0] == '-' || value[0] == '@' || value[0] == '\t' || value[0] == '\r'))
            {
                value = "'" + value;
            }
            bool needsQuotes = value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 || value.Length != field.Length;
            if (!needsQuotes) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public static string Build(IList<string> header, IEnumerable<IList<string>> rows)
        {
            var sb = new StringBuilder();
            sb.Append(JoinRow(header));
            foreach (IList<string> row in rows)
            {
                sb.Append("\r\n");
                sb.Append(JoinRow(row));
            }
            sb.Append("\r\n");
            return sb.ToString();
        }

        public static string Money(decimal value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string JoinRow(IList<string> cells)
        {
            var parts = new List<string>(cells.Count);
            foreach (string cell in cells) parts.Add(Escape(cell));
            return string.Join(",", parts);
        }
    }
}
