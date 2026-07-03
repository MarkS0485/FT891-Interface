using System.Linq;
using System.Reflection;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// FT891Ranges / IntRange: the public single-source-of-truth for the
    /// radio's value limits. (The setters' wire-level clamping is pinned
    /// separately by ClampingTests.)
    /// </summary>
    public class RangesTests
    {
        [Fact]
        public void Clamp_forces_values_into_the_range()
        {
            Assert.Equal(5,   FT891Ranges.TxPowerWatts.Clamp(0));
            Assert.Equal(100, FT891Ranges.TxPowerWatts.Clamp(999));
            Assert.Equal(50,  FT891Ranges.TxPowerWatts.Clamp(50));
            Assert.Equal(1,   FT891Ranges.NoiseReductionLevel.Clamp(-3));
            Assert.Equal(15,  FT891Ranges.NoiseReductionLevel.Clamp(16));
        }

        [Fact]
        public void Contains_is_inclusive_at_both_bounds()
        {
            Assert.True(FT891Ranges.TxPowerWatts.Contains(5));
            Assert.True(FT891Ranges.TxPowerWatts.Contains(100));
            Assert.False(FT891Ranges.TxPowerWatts.Contains(4));
            Assert.False(FT891Ranges.TxPowerWatts.Contains(101));
            Assert.True(FT891Ranges.AfGain.Contains(0));
            Assert.True(FT891Ranges.AfGain.Contains(255));
        }

        [Theory]
        [InlineData(5,   100)]  // TxPowerWatts
        [InlineData(0,   255)]  // gains
        [InlineData(4,   60)]   // KeySpeedWpm
        public void Min_and_max_round_trip(int min, int max)
        {
            var range = new IntRange(min, max);
            Assert.Equal(min, range.Min);
            Assert.Equal(max, range.Max);
        }

        [Fact]
        public void ToString_reads_like_documentation()
            => Assert.Equal("5-100", FT891Ranges.TxPowerWatts.ToString());

        [Fact]
        public void Every_published_range_is_well_formed()
        {
            var fields = typeof(FT891Ranges)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(IntRange))
                .ToList();

            Assert.True(fields.Count >= 18, $"Expected 18+ ranges, found {fields.Count}");
            foreach (var f in fields)
            {
                var r = (IntRange)f.GetValue(null);
                Assert.True(r.Min <= r.Max, $"{f.Name}: Min {r.Min} > Max {r.Max}");
            }
        }
    }
}
