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
        public async Task SetClarifier_uses_RT_then_RC_and_a_step()
        {
            var (cat, io) = NewClient();
            await cat.SetClarifierAsync(true, 150);
            // The FT-891 has no CF command: on/off goes out as RT, the offset
            // as a clear (RC) plus an up/down step (RU/RD).
            Assert.Equal(new[] { "RT1;", "RC;", "RU0150;" }, io.Written);

            io.Written.Clear();
            await cat.SetClarifierAsync(false, -75);
            Assert.Equal(new[] { "RT0;", "RC;", "RD0075;" }, io.Written);
        }

        [Fact]
        public async Task SetContour_writes_on_off_and_frequency_frames()
        {
            var (cat, io) = NewClient();
            await cat.SetContourAsync(true, 500);
            Assert.Equal(new[] { "CO000001;", "CO010500;" }, io.Written);
        }

        [Fact]
        public async Task SetManualNotch_writes_on_off_and_frequency_frames()
        {
            var (cat, io) = NewClient();
            await cat.SetManualNotchAsync(true, 100);
            Assert.Equal(new[] { "BP00001;", "BP01100;" }, io.Written);
        }

        [Fact]
        public async Task SetKeyerMemory_sends_the_message_unpadded()
        {
            var (cat, io) = NewClient();
            await cat.SetKeyerMemoryAsync(1, "CQ");
            Assert.Equal("KM1CQ;", io.Last);
        }

        [Fact]
        public async Task SendCw_loads_keyer_memory_1_and_plays_it()
        {
            var (cat, io) = NewClient();
            await cat.SendCwAsync("cq test");
            // No free-text KY on the FT-891: text goes through KM1 + KY6.
            Assert.Equal(new[] { "KM1CQ TEST;", "KY6;" }, io.Written);
        }

        [Fact]
        public async Task PlayKeyerMemory_maps_slots_to_KY_digits()
        {
            var (cat, io) = NewClient();
            await cat.PlayKeyerMemoryAsync(1);
            Assert.Equal("KY6;", io.Last);
            await cat.PlayKeyerMemoryAsync(5);
            Assert.Equal("KYA;", io.Last);
        }

        [Fact]
        public async Task SetBandwidth_includes_the_on_flag()
        {
            var (cat, io) = NewClient();
            await cat.SetBandwidthAsync(14);
            Assert.Equal("SH0114;", io.Last);
        }

        [Fact]
        public async Task SetDimmer_writes_all_four_fields()
        {
            var (cat, io) = NewClient();
            await cat.SetDimmerAsync(new DimmerSettings(8, 9, 10, 11));
            Assert.Equal("DA08091011;", io.Last);
        }

        [Fact]
        public async Task SetRepeaterShift_sends_the_direction_digit()
        {
            var (cat, io) = NewClient();
            await cat.SetRepeaterShiftAsync(RepeaterShift.Minus);
            Assert.Equal("OS02;", io.Last);
        }

        [Fact]
        public async Task WriteMemory_builds_the_full_status_grid()
        {
            var (cat, io) = NewClient();
            await cat.WriteMemoryAsync(5, 14_250_000, OperatingMode.USB);
            // ch(3) freq(9) clar(+0000) RIT XIT mode VFO tone-mode tone(2) shift
            Assert.Equal("MW005014250000+000000200000;", io.Last);
            Assert.Equal(28, io.Last.Length);

            await cat.WriteMemoryAsync(5, 14_250_000, OperatingMode.USB, "CQ DX");
            Assert.Equal("MT005014250000+0000002000001CQ DX       ;", io.Last);
            Assert.Equal(41, io.Last.Length);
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
