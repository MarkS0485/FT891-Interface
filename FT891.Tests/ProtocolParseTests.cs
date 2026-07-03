using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// Reply-parsing spot-checks  -  the inverse of <see cref="ProtocolFormatTests"/>.
    /// Each test enqueues a canned reply of exactly the <see cref="CatSpec"/> length,
    /// calls a getter, and asserts BOTH the outbound query frame and the parsed
    /// value  -  all in-memory via <see cref="CapturingTransport"/>, no sockets.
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
        [InlineData("ST2;", true)]   // split + 5 kHz also counts as split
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

            io.EnqueueResponse("BY00;");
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
        public async Task GetRepeaterShift_parses_the_direction_digit()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("OS02;");
            Assert.Equal(RepeaterShift.Minus, await cat.GetRepeaterShiftAsync());
            Assert.Equal("OS0;", io.Last);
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
        public async Task GetSMeter_parses_three_digits()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("SM0100;");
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
        [InlineData("+", "0150", '1', true, 150)]
        [InlineData("-", "0075", '0', false, -75)]
        public async Task GetClarifier_decodes_the_IF_frame(string sign, string offset, char rxClar,
                                                            bool on, int hz)
        {
            var (cat, io) = NewClient();
            // Clarifier state lives in IF: sign @14, offset @15..18, RX-clar flag @19.
            io.EnqueueResponse($"IF001014250000{sign}{offset}{rxClar}0200000;");   // 28 bytes
            Assert.Equal((on, hz), await cat.GetClarifierAsync());
            Assert.Equal("IF;", io.Last);
        }

        // ---- packed tuples ----

        [Fact]
        public async Task GetManualNotch_reads_on_off_and_frequency_separately()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("BP00001;");   // on/off frame
            io.EnqueueResponse("BP01100;");   // frequency frame
            Assert.Equal((true, 100), await cat.GetManualNotchAsync());
            Assert.Equal(new[] { "BP00;", "BP01;" }, io.Written);
        }

        [Fact]
        public async Task GetContour_reads_on_off_and_frequency_separately()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("CO000001;");  // on/off frame
            io.EnqueueResponse("CO011500;");  // frequency frame
            Assert.Equal((true, 1500), await cat.GetContourAsync());
            Assert.Equal(new[] { "CO00;", "CO01;" }, io.Written);
        }

        [Fact]
        public async Task GetSpeechProcessorLevel_parses_a_single_level()
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse("PL050;");
            Assert.Equal(50, await cat.GetSpeechProcessorLevelAsync());
            Assert.Equal("PL;", io.Last);
        }

        // ---- records ----

        [Fact]
        public async Task GetRadioInfo_decodes_IF_then_reads_TX_and_split()
        {
            var (cat, io) = NewClient();
            // Real 28-byte IF grid: ch @2..4, freq @5..13, clar @14..19,
            // mode @21, VFO/MEM @22, CTCSS @23, "00" @24..25, shift @26.
            string ifFrame =
                "IF" +
                "025" +         // [2..4]   memory channel 25
                "014250000" +   // [5..13]  14.250 MHz
                "+0000" +       // [14..18] clarifier
                "0" +           // [19]     RX clar off
                "0" +           // [20]     TX clar off
                "2" +           // [21]     mode = USB
                "0" +           // [22]     VFO
                "0" +           // [23]     CTCSS off
                "00" +          // [24..25] fixed
                "0" +           // [26]     simplex
                ";";            // [27]
            Assert.Equal(28, ifFrame.Length);
            io.EnqueueResponse(ifFrame);
            io.EnqueueResponse("TX2;");   // transmitting (PTT)
            io.EnqueueResponse("ST1;");   // split on

            var info = await cat.GetRadioInfoAsync();
            Assert.Equal(new[] { "IF;", "TX;", "ST;" }, io.Written);
            Assert.Equal(new RadioInfo(14_250_000, OperatingMode.USB, true, 0, true, 25), info);
        }

        [Fact]
        public async Task ReadMemory_decodes_the_28_byte_grid()
        {
            var (cat, io) = NewClient();
            // MR shares the IF grid: ch @2..4, freq @5..13, mode @21.
            string mr = "MR" + "005" + "014250000" + "+0000" + "0" + "0"
                      + "3" + "0" + "0" + "00" + "0" + ";";
            Assert.Equal(28, mr.Length);
            io.EnqueueResponse(mr);

            var info = await cat.ReadMemoryAsync(5);
            Assert.Equal("MR005;", io.Last);
            Assert.Equal(14_250_000, info.FrequencyHz);
            Assert.Equal(OperatingMode.CW, info.Mode);
            Assert.Equal(5, info.MemoryChannel); // parsed from the frame's channel field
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

        [Theory]
        [InlineData("KM1CQ TEST;")]                  // variable-length, as the radio sends it
        [InlineData("KM1CQ TEST                                           ;")]
        public async Task GetKeyerMemory_handles_variable_length_replies(string reply)
        {
            var (cat, io) = NewClient();
            io.EnqueueResponse(reply);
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
