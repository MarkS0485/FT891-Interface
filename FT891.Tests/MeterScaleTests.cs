using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// MeterScale: anchor points land exactly, values interpolate between
    /// them, out-of-range input clamps, and every scale is monotonic.
    /// </summary>
    public class MeterScaleTests
    {
        // ---- Anchor exactness ----

        [Theory]
        [InlineData(0,   -54.0)]   // S0
        [InlineData(120,   0.0)]   // S9
        [InlineData(255,  60.0)]   // S9+60
        public void SMeter_anchors(int raw, double expectedDb)
            => Assert.Equal(expectedDb, MeterScale.ToSMeterDb(raw), 3);

        [Theory]
        [InlineData(0,     0.0)]
        [InlineData(255, 100.0)]
        public void Watts_anchors(int raw, double expectedW)
            => Assert.Equal(expectedW, MeterScale.ToWatts(raw), 3);

        [Theory]
        [InlineData(0,   1.0)]
        [InlineData(128, 3.0)]
        [InlineData(255, 5.0)]
        public void Swr_anchors(int raw, double expectedSwr)
            => Assert.Equal(expectedSwr, MeterScale.ToSwr(raw), 3);

        // ---- Interpolation between anchors ----

        [Fact]
        public void Watts_interpolates_linearly()
            => Assert.Equal(128 * 100.0 / 255.0, MeterScale.ToWatts(128), 3);

        [Fact]
        public void SMeter_interpolates_between_S0_and_S9()
            => Assert.Equal(-27.0, MeterScale.ToSMeterDb(60), 3);   // halfway up the S-scale

        [Fact]
        public void Swr_interpolates_between_anchors()
            => Assert.Equal(2.0, MeterScale.ToSwr(64), 3);          // halfway from 1.0 to 3.0

        // ---- Clamping ----

        [Fact]
        public void Out_of_range_input_clamps()
        {
            Assert.Equal(MeterScale.ToWatts(0),     MeterScale.ToWatts(-10));
            Assert.Equal(MeterScale.ToWatts(255),   MeterScale.ToWatts(999));
            Assert.Equal(MeterScale.ToSMeterDb(0),  MeterScale.ToSMeterDb(-1));
            Assert.Equal(MeterScale.ToSwr(255),     MeterScale.ToSwr(1000));
        }

        // ---- Monotonicity ----

        [Fact]
        public void All_scales_are_monotonic_over_the_raw_range()
        {
            for (int raw = 1; raw <= 255; raw++)
            {
                Assert.True(MeterScale.ToSMeterDb(raw) >= MeterScale.ToSMeterDb(raw - 1));
                Assert.True(MeterScale.ToWatts(raw)    >= MeterScale.ToWatts(raw - 1));
                Assert.True(MeterScale.ToSwr(raw)      >= MeterScale.ToSwr(raw - 1));
            }
        }

        // ---- FormatSMeter ----

        [Theory]
        [InlineData(0,   "S0")]
        [InlineData(120, "S9")]
        [InlineData(165, "S9+20")]   // (165-120)/135 * 60 = 20 dB over
        [InlineData(255, "S9+60")]
        public void FormatSMeter_reads_like_an_operator(int raw, string expected)
            => Assert.Equal(expected, MeterScale.FormatSMeter(raw));

        [Fact]
        public void FormatSMeter_over_range_starts_with_S9_plus()
            => Assert.StartsWith("S9+", MeterScale.FormatSMeter(200));
    }
}
