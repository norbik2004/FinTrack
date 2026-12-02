using System.Globalization;

namespace FinTrack.Modules.Portfolio.Api.Export;

internal static class AmountParser
{
    public static bool TryParse(string? raw, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var normalized = raw.Trim()
            .Replace('\u00A0', ' ')
            .Replace(" ", "", StringComparison.Ordinal);

        if (normalized.Contains(',') && normalized.Contains('.'))
        {
            // 1.234,56 or 1,234.56
            var lastComma = normalized.LastIndexOf(',');
            var lastDot = normalized.LastIndexOf('.');
            if (lastComma > lastDot)
            {
                normalized = normalized.Replace(".", "", StringComparison.Ordinal).Replace(',', '.');
            }
            else
            {
                normalized = normalized.Replace(",", "", StringComparison.Ordinal);
            }
        }
        else if (normalized.Contains(','))
        {
            normalized = normalized.Replace(',', '.');
        }

        return decimal.TryParse(
            normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }
}
