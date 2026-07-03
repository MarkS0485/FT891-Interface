using System;
using System.Globalization;
using System.Text;

namespace FT891.Core
{
    /// <summary>
    /// Frequency formatting and parsing helpers. All output is
    /// culture-invariant  -  <c>'.'</c> dial separators, <c>','</c> thousands
    /// groups and <c>'.'</c> decimal points regardless of the host culture.
    /// </summary>
    /// <remarks>
    /// Parsing rule worth knowing: <b>without</b> a unit suffix every
    /// <c>'.'</c>/<c>','</c> is treated as a group separator, so
    /// <c>"14.250.000"</c> parses to 14 250 000 Hz  -  and <c>"14.25"</c>
    /// parses to <b>1425 Hz</b>, not 14.25 MHz. Add a unit
    /// (<c>"14.25 MHz"</c>) when you mean a decimal point.
    /// </remarks>
    public static class FrequencyFormat
    {
        /// <summary>
        /// Formats a frequency the way the radio's dial shows it: digits in
        /// groups of three separated by dots  -  14250000 -> <c>"14.250.000"</c>,
        /// 145000 -> <c>"145.000"</c>, 500 -> <c>"500"</c>.
        /// </summary>
        /// <param name="hz">Frequency in Hz.</param>
        /// <returns>The dial-style string.</returns>
        public static string ToFormattedString(this long hz)
        {
            // Format the magnitude from its digit string (avoids Math.Abs
            // overflow on long.MinValue; frequencies are non-negative anyway).
            string digits = hz.ToString(CultureInfo.InvariantCulture);
            string sign = "";
            if (digits[0] == '-') { sign = "-"; digits = digits.Substring(1); }

            var sb = new StringBuilder(digits.Length + digits.Length / 3 + 1);
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) sb.Append('.');
                sb.Append(digits[i]);
            }
            return sign + sb;
        }

        /// <summary>
        /// Formats a frequency in megahertz with a unit suffix  - 
        /// 14250000 -> <c>"14.250000 MHz"</c>.
        /// </summary>
        /// <param name="hz">Frequency in Hz.</param>
        /// <param name="decimals">Decimal places to show; clamped to 0-6. Default 6.</param>
        /// <returns>The megahertz string.</returns>
        public static string ToMegahertzString(this long hz, int decimals = 6)
        {
            decimals = Num.Clamp(decimals, 0, 6);
            return (hz / 1_000_000.0).ToString("F" + decimals, CultureInfo.InvariantCulture) + " MHz";
        }

        /// <summary>
        /// Formats a frequency in kilohertz with thousands grouping and a unit
        /// suffix  -  14250000 -> <c>"14,250.000 kHz"</c>.
        /// </summary>
        /// <param name="hz">Frequency in Hz.</param>
        /// <param name="decimals">Decimal places to show; clamped to 0-6. Default 3.</param>
        /// <returns>The kilohertz string.</returns>
        public static string ToKilohertzString(this long hz, int decimals = 3)
        {
            decimals = Num.Clamp(decimals, 0, 6);
            return (hz / 1000.0).ToString("N" + decimals, CultureInfo.InvariantCulture) + " kHz";
        }

        /// <summary>
        /// Parses a human-entered frequency into Hz. Accepts plain digits,
        /// grouped digits (<c>"14.250.000"</c>, <c>"14,250,000"</c>,
        /// <c>"14 250 000"</c>, <c>"14_250_000"</c>) and unit-suffixed decimals
        /// (<c>"14.25 MHz"</c>, <c>"14250 kHz"</c>, <c>"7100000 Hz"</c>  - 
        /// case-insensitive, space optional).
        /// </summary>
        /// <param name="text">The text to parse.</param>
        /// <param name="hz">The parsed frequency in Hz, or 0 on failure.</param>
        /// <returns>True when the text parsed cleanly; false for null, empty,
        /// negative, malformed, or out-of-range input.</returns>
        /// <remarks>
        /// Without a unit, every <c>'.'</c>/<c>','</c> is a group separator  - 
        /// <c>"14.25"</c> is <b>1425 Hz</b>. With a unit, at most one
        /// <c>'.'</c>/<c>','</c> is allowed and acts as the decimal point;
        /// fractional digits beyond the unit's resolution are truncated.
        /// </remarks>
        public static bool TryParseFrequency(string text, out long hz)
        {
            hz = 0;
            if (text == null) return false;
            text = text.Trim();
            if (text.Length == 0) return false;

            // Unit suffix  -  longest first, since everything ends with "Hz".
            long multiplier = 1;
            bool hasUnit = false;
            if (text.EndsWith("MHz", StringComparison.OrdinalIgnoreCase))
            { multiplier = 1_000_000; hasUnit = true; text = text.Substring(0, text.Length - 3).TrimEnd(); }
            else if (text.EndsWith("kHz", StringComparison.OrdinalIgnoreCase))
            { multiplier = 1_000; hasUnit = true; text = text.Substring(0, text.Length - 3).TrimEnd(); }
            else if (text.EndsWith("Hz", StringComparison.OrdinalIgnoreCase))
            { multiplier = 1; hasUnit = true; text = text.Substring(0, text.Length - 2).TrimEnd(); }

            // Spaces and underscores are always pure separators.
            text = text.Replace(" ", "").Replace("_", "");
            if (text.Length == 0) return false;

            if (!hasUnit)
            {
                // No unit: '.' and ',' are group separators; digits are literal Hz.
                text = text.Replace(".", "").Replace(",", "");
                if (text.Length == 0) return false;
                foreach (char c in text)
                    if (c < '0' || c > '9') return false;
                return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out hz);
            }

            // With a unit: at most one '.'/','  -  the decimal point.
            int sepCount = 0, sepIndex = -1;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '.' || c == ',') { sepCount++; sepIndex = i; }
                else if (c < '0' || c > '9') return false;
            }
            if (sepCount > 1) return false;

            string intPart  = sepIndex < 0 ? text : text.Substring(0, sepIndex);
            string fracPart = sepIndex < 0 ? ""   : text.Substring(sepIndex + 1);
            if (intPart.Length == 0 && fracPart.Length == 0) return false;

            // Integer-exact: scale the fraction to the unit's digit count
            // (6 for MHz, 3 for kHz, 0 for Hz); excess digits truncate.
            int fracDigits = multiplier == 1_000_000 ? 6 : multiplier == 1_000 ? 3 : 0;
            if (fracPart.Length > fracDigits) fracPart = fracPart.Substring(0, fracDigits);
            fracPart = fracPart.PadRight(fracDigits, '0');

            if (!long.TryParse(intPart.Length == 0 ? "0" : intPart,
                               NumberStyles.None, CultureInfo.InvariantCulture, out long whole))
                return false;
            long frac = 0;
            if (fracDigits > 0 &&
                !long.TryParse(fracPart, NumberStyles.None, CultureInfo.InvariantCulture, out frac))
                return false;

            try { checked { hz = whole * multiplier + frac; } }
            catch (OverflowException) { hz = 0; return false; }
            return true;
        }
    }
}
