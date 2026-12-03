using System.Globalization;
using System.Text.RegularExpressions;

namespace InXeLaTeXbot.Infrastructure;

/// <summary>
/// Small helper that applies the Python-style <c>%d</c>/<c>%s</c>/<c>%f</c> placeholders
/// used in <c>resources/strings.json</c>.
/// </summary>
internal static class StringFormatting {
    public static String Format(String format, params Object?[] values) {
        Int32 index = 0;
        return Regex.Replace(format, "%[dsf]", match => {
            if (index >= values.Length) {
                return match.Value;
            }

            Object? value = values[index];
            index++;
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? String.Empty;
        });
    }
}
