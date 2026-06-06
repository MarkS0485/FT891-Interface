using System;
using System.Globalization;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// RadioInfo / MeterReading .ToFormattedString(): one-line human
    /// summaries, culture-invariant.
    /// </summary>
    public class FormattingTests
    {
        private static RadioInfo Info(bool tx = false, bool split = false)
            => new RadioInfo(14_250_000, OperatingMode.USB, tx, 0, split, 25);

        [Fact]
        public void RadioInfo_base_summary()
            => Assert.Equal("14.250.000  USB  ch 025", Info().ToFormattedString());

        [Fact]
        public void RadioInfo_appends_TX_when_transmitting()
            => Assert.Equal("14.250.000  USB  ch 025  TX", Info(tx: true).ToFormattedString());

        [Fact]
        public void RadioInfo_appends_SPLIT_when_split()
            => Assert.Equal("14.250.000  USB  ch 025  SPLIT", Info(split: true).ToFormattedString());

        [Fact]
        public void RadioInfo_appends_both_in_TX_then_SPLIT_order()
            => Assert.Equal("14.250.000  USB  ch 025  TX  SPLIT",
                            Info(tx: true, split: true).ToFormattedString());

        [Fact]
        public void MeterReading_signal_uses_the_s_meter_scale()
            => Assert.Equal("S9+20", new MeterReading(MeterType.Signal, 165).ToFormattedString());

        [Fact]
        public void MeterReading_power_reads_in_whole_watts()
        {
            int raw = 120;
            string expected = MeterScale.ToWatts(raw).ToString("F0", CultureInfo.InvariantCulture) + " W";
            Assert.Equal(expected, new MeterReading(MeterType.Power, raw).ToFormattedString());
        }

        [Fact]
        public void MeterReading_swr_reads_as_a_ratio()
            => Assert.Equal("3.0:1", new MeterReading(MeterType.SWR, 128).ToFormattedString());

        [Fact]
        public void MeterReading_uncalibrated_meters_fall_back_to_raw()
            => Assert.Equal("ALC 128", new MeterReading(MeterType.ALC, 128).ToFormattedString());

        [Fact]
        public void Summaries_are_unaffected_by_a_comma_decimal_culture()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal("3.0:1", new MeterReading(MeterType.SWR, 128).ToFormattedString());
                Assert.Equal("14.250.000  USB  ch 025", Info().ToFormattedString());
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }
    }
}
