using System.Globalization;
using Windows.Globalization.NumberFormatting;

namespace HebrewTaskbarWidget.Controls
{
    /// <summary>מספרים בשדות ההגדרות: מקבל גם פסיק עשרוני ("40,71"), ומציג עם נקודה.
    /// בלי זה NumberBox מפרש פסיק כמפריד אלפים או דוחה את הקלט.</summary>
    public sealed partial class DecimalCommaNumberFormatter : INumberFormatter2, INumberParser
    {
        public static DecimalCommaNumberFormatter Instance { get; } = new();

        public string FormatDouble(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

        public string FormatInt(long value) => value.ToString(CultureInfo.InvariantCulture);

        public string FormatUInt(ulong value) => value.ToString(CultureInfo.InvariantCulture);

        public double? ParseDouble(string text)
        {
            string normalized = (text ?? string.Empty).Trim().Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value)
                ? value
                : null;
        }

        public long? ParseInt(string text) => ParseDouble(text) is double d && d == Math.Floor(d) && Math.Abs(d) < long.MaxValue ? (long)d : null;

        public ulong? ParseUInt(string text) => ParseInt(text) is long l && l >= 0 ? (ulong)l : null;
    }
}
