using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// Reply-parsing spot-checks — the inverse of <see cref="ProtocolFormatTests"/>.
    /// Each test enqueues a canned reply of exactly the <see cref="CatSpec"/> length,
    /// calls a getter, and asserts BOTH the outbound query frame and the parsed
    /// value — all in-memory via <see cref="CapturingTransport"/>, no sockets.
    /// </summary>
    public class ProtocolParseTests
    {
        private static (FT891Cat cat, CapturingTransport io) NewClient()
        {
            var io = new CapturingTransport();
            var cat = new FT891Cat(io);
            cat.Connect();
            return (cat, io);
        }

        // ---- booleans (flag character at index [2] and at [3]) ----

        [Theory]
        [InlineData("ST1;", true)]
        [InlineData("ST0;", false)]
        public async Task GetSplit_parses_flag_at_index_2(string reply, bool expected)
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse(reply);
            bool split = await cat.GetSplitAsync();
            Assert.Equal("ST;", io.Last);
            Assert.Equal(expected, split);
        }

        [Theory]
        [InlineData("PA01;", true)]
        [InlineData("PA00;", false)]
        public async Task GetPreamp_parses_flag_at_index_3(string reply, bool expected)
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse(reply);
            bool on = await cat.GetPreampAsync();
            Assert.Equal("PA0;", io.Last);
            Assert.Equal(expected, on);
        }

        [Fact]
        public async Task GetPower_Busy_Lock_parse_booleans_and_send_right_queries()
        {
            var (cat, io) = NewClient();

            io.EnqueueResponse("PS1;");
            Assert.True(await cat.GetPowerAsync());
            Assert.Equal("PS;", io.Last);

            io.EnqueueResponse("BY0;");
            Assert.False(await cat.GetBusyAsync());
            Assert.Equal("BY;", io.Last);

            io.EnqueueResponse("LK1;");
            Assert.True(await cat.GetLockAsync());
            Assert.Equal("LK;", io.Last);
        }

        // ---- plain integers, Substring(2, N) ----

        [Fact]
        public async Task GetVfoB_parses_nine_digit_frequency()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("FB007100000;");
            Assert.Equal(7_100_000, await cat.GetVfoBFrequencyAsync());
            Assert.Equal("FB;", io.Last);
        }

        [Fact]
        public async Task GetTxPower_parses_three_digits()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("PC025;");
            Assert.Equal(25, await cat.GetTxPowerAsync());
            Assert.Equal("PC;", io.Last);
        }

        [Fact]
        public async Task GetMemoryChannel_parses_three_digits()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("MC012;");
            Assert.Equal(12, await cat.GetMemoryChannelAsync());
            Assert.Equal("MC;", io.Last);
        }

        [Fact]
        public async Task GetOffset_parses_nine_digits()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("OS000100000;");
            Assert.Equal(100_000, await cat.GetOffsetAsync());
            Assert.Equal("OS;", io.Last);
        }

        // ---- selector integers, Substring(3, N) ----

        [Fact]
        public async Task GetAfGain_parses_after_the_vfo_selector()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("AG0123;");
            Assert.Equal(123, await cat.GetAfGainAsync());
            Assert.Equal("AG0;", io.Last);
        }

        [Fact]
        public async Task GetSMeter_parses_four_digits()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("SM00100;");
            Assert.Equal(100, await cat.GetSMeterAsync());
            Assert.Equal("SM0;", io.Last);
        }

        [Fact]
        public async Task GetNoiseReductionLevel_parses_two_digits()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("RL012;");
            Assert.Equal(12, await cat.GetNoiseReductionLevelAsync());
            Assert.Equal("RL0;", io.Last);
        }

        // ---- enums ----

        [Theory]
        [InlineData("MD05;", OperatingMode.AM)]
        [InlineData("MD07;", OperatingMode.CW_R)]
        [InlineData("MD0C;", OperatingMode.DATA_USB)] // hex digit
        public async Task GetMode_parses_hex_mode_digit(string reply, OperatingMode expected)
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse(reply);
            Assert.Equal(expected, await cat.GetModeAsync());
            Assert.Equal("MD0;", io.Last);
        }

        [Fact]
        public async Task GetAgcMode_parses_enum()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("GT03;");
            Assert.Equal(AgcMode.Slow, await cat.GetAgcModeAsync());
            Assert.Equal("GT0;", io.Last);
        }

        [Fact]
        public async Task GetScanMode_and_BreakIn_parse_enums()
        {
            var (cat, io) = NewClient();

            io.EnqueueResponse("SC2;");
            Assert.Equal(ScanMode.Down, await cat.GetScanModeAsync());
            Assert.Equal("SC;", io.Last);

            io.EnqueueResponse("BI1;");
            Assert.Equal(BreakInMode.SemiBreakIn, await cat.GetBreakInModeAsync());
            Assert.Equal("BI;", io.Last);
        }

        // ---- sign + magnitude tuples ----

        [Theory]
        [InlineData("IS01-0200;", true, -200)]
        [InlineData("IS00+0120;", false, 120)]
        public async Task GetIfShift_parses_sign_and_magnitude(string reply, bool on, int shift)
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse(reply);
            Assert.Equal((on, shift), await cat.GetIfShiftAsync());
            Assert.Equal("IS0;", io.Last);
        }

        [Theory]
        [InlineData("CF01+0150;", true, 150)]
        [InlineData("CF00-0075;", false, -75)]
        public async Task GetClarifier_parses_sign_and_magnitude(string reply, bool on, int hz)
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse(reply);
            Assert.Equal((on, hz), await cat.GetClarifierAsync());
            Assert.Equal("CF0;", io.Last);
        }

        // ---- packed tuples ----

        [Fact]
        public async Task GetManualNotch_parses_flag_and_frequency()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("BP010100;");
            Assert.Equal((true, 100), await cat.GetManualNotchAsync());
            Assert.Equal("BP0;", io.Last);
        }

        [Fact]
        public async Task GetContour_parses_flag_level_and_bias()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("CO0101000050;");
            Assert.Equal((true, 100, 50), await cat.GetContourAsync());
            Assert.Equal("CO0;", io.Last);
        }

        [Fact]
        public async Task GetSpeechProcessorLevel_parses_input_and_output()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("PL050075;");
            Assert.Equal((50, 75), await cat.GetSpeechProcessorLevelAsync());
            Assert.Equal("PL;", io.Last);
        }

        // ---- records ----

        [Fact]
        public async Task GetRadioInfo_decodes_the_IF_status_frame()
        {
            var (cat, io) = NewClient();
            // IF status frame = 34 bytes. Field offsets used by FT891Cat.GetRadioInfoAsync:
            //   [2..10] freq(9) · [17..19] mem ch(3) · [21] mode hex · [28] TX · [32] split · [33] ';'
            string ifFrame =
                "IF" +
                "014250000" + // [2..10]  14.250 MHz
                "000000" +    // [11..16] filler
                "025" +       // [17..19] memory channel 25
                "0" +         // [20]     filler
                "2" +         // [21]     mode = USB
                "000000" +    // [22..27] filler
                "1" +         // [28]     transmitting
                "000" +       // [29..31] filler
                "1" +         // [32]     split on
                ";";          // [33]
            Assert.Equal(34, ifFrame.Length);
            io.EnqueueResponse(ifFrame);

            var info = await cat.GetRadioInfoAsync();
            Assert.Equal("IF;", io.Last);
            Assert.Equal(new RadioInfo(14_250_000, OperatingMode.USB, true, 0, true, 25), info);
        }

        [Fact]
        public async Task ReadMemory_decodes_frequency_and_mode()
        {
            var (cat, io) = NewClient();
            // MR block = 28 bytes. FT891Cat reads [5..13] freq(9) and [15] mode hex.
            string mr =
                "MR" +
                "005" +         // [2..4]   channel field
                "014250000" +   // [5..13]  freq
                "0" +           // [14]     filler
                "3" +           // [15]     mode = CW
                "00000000000" + // [16..26] filler (11)
                ";";            // [27]
            Assert.Equal(28, mr.Length);
            io.EnqueueResponse(mr);

            var info = await cat.ReadMemoryAsync(5);
            Assert.Equal("MR005;", io.Last);
            Assert.Equal(14_250_000, info.FrequencyHz);
            Assert.Equal(OperatingMode.CW, info.Mode);
            Assert.Equal(5, info.MemoryChannel); // echoed from the argument, not parsed
        }

        // ---- strings ----

        [Fact]
        public async Task GetRadioId_strips_prefix_and_terminator()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("ID0650;");
            Assert.Equal("0650", await cat.GetRadioIdAsync());
            Assert.Equal("ID;", io.Last);
        }

        [Fact]
        public async Task GetKeyerMemory_trims_padding_from_the_slot()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("KM1" + "CQ TEST".PadRight(50) + ";"); // 54-byte frame
            Assert.Equal("CQ TEST", await cat.GetKeyerMemoryAsync(1));
            Assert.Equal("KM1;", io.Last);
        }

        // ---- meter ----

        [Fact]
        public async Task ReadMeter_returns_type_and_value()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("RM5123;");
            Assert.Equal(new MeterReading(MeterType.Power, 123), await cat.ReadMeterAsync(MeterType.Power));
            Assert.Equal("RM5;", io.Last);
        }
    }
}
