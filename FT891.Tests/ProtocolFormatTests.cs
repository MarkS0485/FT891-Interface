using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// Spot-checks that FT891Cat builds correctly formatted CAT frames. Uses a
    /// capturing transport so we assert on the literal bytes that go out on the wire.
    /// </summary>
    public class ProtocolFormatTests
    {
        private static (FT891Cat cat, CapturingTransport io) NewClient()
        {
            var io = new CapturingTransport();
            var cat = new FT891Cat(io);
            cat.Connect();
            return (cat, io);
        }

        [Fact]
        public async Task SetVfoA_pads_frequency_to_nine_digits()
        {
            var (cat, io) = NewClient();
            await cat.SetVfoAFrequencyAsync(14_250_000);
            Assert.Equal("FA014250000;", io.Last);
        }

        [Fact]
        public async Task SetVfoB_formats_with_FB_prefix()
        {
            var (cat, io) = NewClient();
            await cat.SetVfoBFrequencyAsync(7_100_000);
            Assert.Equal("FB007100000;", io.Last);
        }

        [Fact]
        public async Task SetMode_uses_single_hex_digit()
        {
            var (cat, io) = NewClient();
            await cat.SetModeAsync(OperatingMode.CW);
            Assert.Equal("MD03;", io.Last);

            await cat.SetModeAsync(OperatingMode.DATA_USB); // 0xC
            Assert.Equal("MD0C;", io.Last);
        }

        [Theory]
        [InlineData(25, "PC025;")]
        [InlineData(200, "PC100;")] // clamps high to 100
        [InlineData(1, "PC005;")]   // clamps low to 5
        public async Task SetTxPower_clamps_and_pads(int watts, string expected)
        {
            var (cat, io) = NewClient();
            await cat.SetTxPowerAsync(watts);
            Assert.Equal(expected, io.Last);
        }

        [Fact]
        public async Task SetAfGain_includes_vfo_selector()
        {
            var (cat, io) = NewClient();
            await cat.SetAfGainAsync(100);
            Assert.Equal("AG0100;", io.Last);
        }

        [Fact]
        public async Task SelectBand_pads_to_two_digits()
        {
            var (cat, io) = NewClient();
            await cat.SelectBandAsync(BandSelect.Band20m); // 5
            Assert.Equal("BS05;", io.Last);
        }

        [Fact]
        public async Task SetIfShift_encodes_sign_and_magnitude()
        {
            var (cat, io) = NewClient();
            await cat.SetIfShiftAsync(true, -200);
            Assert.Equal("IS01-0200;", io.Last);

            await cat.SetIfShiftAsync(false, 120);
            Assert.Equal("IS00+0120;", io.Last);
        }

        [Fact]
        public async Task SetClarifier_encodes_sign()
        {
            var (cat, io) = NewClient();
            await cat.SetClarifierAsync(true, 150);
            Assert.Equal("CF01+0150;", io.Last);
        }

        [Fact]
        public async Task SetContour_packs_level_and_bias()
        {
            var (cat, io) = NewClient();
            await cat.SetContourAsync(true, 100, 50);
            Assert.Equal("CO0101000050;", io.Last);
        }

        [Fact]
        public async Task SetManualNotch_packs_flag_and_frequency()
        {
            var (cat, io) = NewClient();
            await cat.SetManualNotchAsync(true, 100);
            Assert.Equal("BP010100;", io.Last);
        }

        [Fact]
        public async Task SetKeyerMemory_pads_message_to_fifty_chars()
        {
            var (cat, io) = NewClient();
            await cat.SetKeyerMemoryAsync(1, "CQ");
            Assert.StartsWith("KM1CQ", io.Last);
            Assert.Equal(54, io.Last.Length);
            Assert.EndsWith(";", io.Last);
        }

        [Fact]
        public async Task GetMode_sends_read_request_and_parses_reply()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("MD03;");
            var mode = await cat.GetModeAsync();
            Assert.Equal("MD0;", io.Last);
            Assert.Equal(OperatingMode.CW, mode);
        }

        [Fact]
        public async Task GetVfoA_sends_FA_query_and_parses_nine_digits()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("FA014250000;");
            long hz = await cat.GetVfoAFrequencyAsync();
            Assert.Equal("FA;", io.Last);
            Assert.Equal(14_250_000, hz);
        }

        [Fact]
        public async Task SetMemoryChannel_pads_to_three_digits()
        {
            var (cat, io) = NewClient();
            await cat.SetMemoryChannelAsync(12);
            Assert.Equal("MC012;", io.Last);
        }
    }
}
