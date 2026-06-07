using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// Verifies that setters clamp out-of-range values to the radio's documented
    /// limits (via the Num.Clamp helper) and pad to the right field width before
    /// the frame goes out. Asserted on the literal bytes via CapturingTransport.
    /// </summary>
    public class ClampingTests
    {
        private static (FT891Cat cat, CapturingTransport io) NewClient()
        {
            var io = new CapturingTransport();
            var cat = new FT891Cat(io);
            cat.Connect();
            return (cat, io);
        }

        [Theory]
        [InlineData(2,  "KS004;")] // below 4  -> 4
        [InlineData(30, "KS030;")] // in range
        [InlineData(99, "KS060;")] // above 60 -> 60
        public async Task SetKeySpeed_clamps_4_to_60(int wpm, string expected)
        {
            var (cat, io) = NewClient();
            await cat.SetKeySpeedAsync(wpm);
            Assert.Equal(expected, io.Last);
        }

        [Theory]
        [InlineData(0,  "RL001;")] // below 1  -> 1
        [InlineData(8,  "RL008;")]
        [InlineData(99, "RL015;")] // above 15 -> 15
        public async Task SetNoiseReductionLevel_clamps_1_to_15(int level, string expected)
        {
            var (cat, io) = NewClient();
            await cat.SetNoiseReductionLevelAsync(level);
            Assert.Equal(expected, io.Last);
        }

        [Theory]
        [InlineData(-1, "NL0000;")] // below 0  -> 0
        [InlineData(5,  "NL0005;")]
        [InlineData(99, "NL0010;")] // above 10 -> 10
        public async Task SetNoiseBlankerLevel_clamps_0_to_10(int level, string expected)
        {
            var (cat, io) = NewClient();
            await cat.SetNoiseBlankerLevelAsync(level);
            Assert.Equal(expected, io.Last);
        }

        [Theory]
        [InlineData(-5,  "AG0000;")] // below 0   -> 0
        [InlineData(100, "AG0100;")]
        [InlineData(999, "AG0255;")] // above 255 -> 255
        public async Task SetAfGain_clamps_0_to_255(int level, string expected)
        {
            var (cat, io) = NewClient();
            await cat.SetAfGainAsync(level);
            Assert.Equal(expected, io.Last);
        }

        [Theory]
        [InlineData(-5,  "VG000;")] // below 0   -> 0
        [InlineData(50,  "VG050;")]
        [InlineData(999, "VG100;")] // above 100 -> 100
        public async Task SetVoxGain_clamps_0_to_100(int level, string expected)
        {
            var (cat, io) = NewClient();
            await cat.SetVoxGainAsync(level);
            Assert.Equal(expected, io.Last);
        }

        [Theory]
        [InlineData(0,    "SD0030;")] // below 30   -> 30
        [InlineData(300,  "SD0300;")]
        [InlineData(9999, "SD3000;")] // above 3000 -> 3000
        public async Task SetSemiBreakInDelay_clamps_30_to_3000(int ms, string expected)
        {
            var (cat, io) = NewClient();
            await cat.SetSemiBreakInDelayAsync(ms);
            Assert.Equal(expected, io.Last);
        }

        [Theory]
        [InlineData(99, "CN00049;")] // above 49 -> 49
        [InlineData(12, "CN00012;")]
        public async Task SetCtcssDcsNumber_clamps_to_49(int n, string expected)
        {
            var (cat, io) = NewClient();
            await cat.SetCtcssDcsNumberAsync(n);
            Assert.Equal(expected, io.Last);
        }

        [Fact]
        public async Task SetSpeechProcessorLevel_clamps_0_to_100()
        {
            var (cat, io) = NewClient();
            await cat.SetSpeechProcessorLevelAsync(999);
            Assert.Equal("PL100;", io.Last);
        }

        [Fact]
        public async Task SetManualNotch_clamps_frequency_1_to_320()
        {
            var (cat, io) = NewClient();
            await cat.SetManualNotchAsync(true, 99999);
            Assert.Equal("BP01320;", io.Last);
        }

        [Fact]
        public async Task SetKeyerMemory_truncates_message_to_fifty_chars()
        {
            var (cat, io) = NewClient();
            await cat.SetKeyerMemoryAsync(1, new string('A', 60));
            Assert.Equal("KM1" + new string('A', 50) + ";", io.Last);
            Assert.Equal(54, io.Last.Length);
        }

        [Fact]
        public async Task SetKeyerMemory_clamps_slot_1_to_5()
        {
            var (cat, io) = NewClient();
            await cat.SetKeyerMemoryAsync(9, "X");
            Assert.StartsWith("KM5", io.Last); // slot clamped to 5
        }

        [Fact]
        public async Task WriteMemory_without_tag_builds_the_28_byte_MW_frame()
        {
            var (cat, io) = NewClient();
            await cat.WriteMemoryAsync(5, 14_250_000, OperatingMode.USB);
            Assert.Equal("MW005" + "014250000" + "+0000" + "00" + "2" + "00000" + ";", io.Last);
            Assert.Equal(28, io.Last.Length);
        }
    }
}
