using System.Globalization;
using System.Threading;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// FrequencyFormat: dial-style grouping, unit-scaled strings, and the
    /// TryParseFrequency rules  -  all culture-invariant.
    /// </summary>
    public class FrequencyFormatTests
    {
        // ---- Dial style ----

        [Theory]
        [InlineData(0L,           "0")]
        [InlineData(500L,         "500")]
        [InlineData(1_000L,       "1.000")]
        [InlineData(145_000L,     "145.000")]
        [InlineData(7_100_000L,   "7.100.000")]
        [InlineData(14_250_000L,  "14.250.000")]
        [InlineData(430_000_000L, "430.000.000")]
        public void Dial_style_groups_in_threes(long hz, string expected)
            => Assert.Equal(expected, hz.ToFormattedString());

        // ---- Unit-scaled ----

        [Fact]
        public void Megahertz_string_defaults_to_six_decimals()
            => Assert.Equal("14.250000 MHz", 14_250_000L.ToMegahertzString());

        [Theory]
        [InlineData(4,   "14.2500 MHz")]
        [InlineData(3,   "14.250 MHz")]
        [InlineData(0,   "14 MHz")]
        [InlineData(99,  "14.250000 MHz")]   // decimals clamp to 6
        [InlineData(-5,  "14 MHz")]          // decimals clamp to 0
        public void Megahertz_string_honours_and_clamps_decimals(int decimals, string expected)
            => Assert.Equal(expected, 14_250_000L.ToMegahertzString(decimals));

        [Fact]
        public void Kilohertz_string_uses_comma_groups_and_dot_decimal()
        {
            Assert.Equal("14,250.000 kHz", 14_250_000L.ToKilohertzString());
            Assert.Equal("7,100.000 kHz",  7_100_000L.ToKilohertzString());
            Assert.Equal("145.0 kHz",      145_000L.ToKilohertzString(1));
        }

        // ---- Culture invariance ----

        [Fact]
        public void Output_is_unaffected_by_a_comma_decimal_culture()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");   // swaps '.' and ','
                Assert.Equal("14.250.000",     14_250_000L.ToFormattedString());
                Assert.Equal("14.250000 MHz",  14_250_000L.ToMegahertzString());
                Assert.Equal("14,250.000 kHz", 14_250_000L.ToKilohertzString());
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        // ---- TryParseFrequency: accepted shapes ----

        [Theory]
        [InlineData("14250000",        14_250_000L)]
        [InlineData("14.250.000",      14_250_000L)]
        [InlineData("14,250,000",      14_250_000L)]
        [InlineData("14 250 000",      14_250_000L)]
        [InlineData("14_250_000",      14_250_000L)]
        [InlineData("14.250000 MHz",   14_250_000L)]
        [InlineData("14.25MHz",        14_250_000L)]
        [InlineData("14.25 mhz",       14_250_000L)]
        [InlineData("14250 kHz",       14_250_000L)]
        [InlineData("7100000 Hz",      7_100_000L)]
        [InlineData(".5 MHz",          500_000L)]
        [InlineData("14.25",           1_425L)]      // no unit: '.' is a group separator
        [InlineData("500",             500L)]
        [InlineData("14.2500001 MHz",  14_250_000L)] // excess frac digits truncate
        public void TryParse_accepts(string text, long expectedHz)
        {
            Assert.True(FrequencyFormat.TryParseFrequency(text, out long hz));
            Assert.Equal(expectedHz, hz);
        }

        // ---- TryParseFrequency: rejected shapes ----

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("abc")]
        [InlineData("14.250.000 MHz")]   // two separators with a unit
        [InlineData("14.25.0 MHz")]
        [InlineData("14..25 MHz")]
        [InlineData("-14250000")]
        [InlineData("MHz")]
        [InlineData("kHz")]
        public void TryParse_rejects(string text)
        {
            Assert.False(FrequencyFormat.TryParseFrequency(text, out long hz));
            Assert.Equal(0, hz);
        }
    }
}
