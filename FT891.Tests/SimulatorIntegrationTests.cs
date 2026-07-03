using System;
using System.Threading.Tasks;
using FT891.Core;
using FT891.Simulator;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// Spins up the FT891.Simulator in-process and drives a real FT891Cat client
    /// against it over a TCP loopback socket, exercising a full set/get round-trip
    /// for every command group.
    /// </summary>
    public class SimulatorIntegrationTests : IDisposable
    {
        private readonly SimulatorServer _server;
        private readonly FT891Cat        _cat;

        public SimulatorIntegrationTests()
        {
            _server = new SimulatorServer(port: 0, log: _ => { }); // ephemeral port, quiet
            _server.Start();
            _cat = new FT891Cat(new TcpCatTransport("127.0.0.1", _server.Port, timeoutMs: 2000));
            _cat.Connect();
        }

        public void Dispose()
        {
            _cat.Dispose();
            _server.Dispose();
        }

        // ---- VFO / frequency ----
        [Fact]
        public async Task VfoA_frequency_roundtrip()
        {
            await _cat.SetVfoAFrequencyAsync(7_150_000);
            Assert.Equal(7_150_000, await _cat.GetVfoAFrequencyAsync());
        }

        [Fact]
        public async Task VfoB_frequency_roundtrip()
        {
            await _cat.SetVfoBFrequencyAsync(21_300_000);
            Assert.Equal(21_300_000, await _cat.GetVfoBFrequencyAsync());
        }

        // ---- Mode ----
        [Theory]
        [InlineData(OperatingMode.LSB)]
        [InlineData(OperatingMode.USB)]
        [InlineData(OperatingMode.CW)]
        [InlineData(OperatingMode.DATA_USB)]
        [InlineData(OperatingMode.C4FM)]
        public async Task Mode_roundtrip(OperatingMode mode)
        {
            await _cat.SetModeAsync(mode);
            Assert.Equal(mode, await _cat.GetModeAsync());
        }

        // ---- Memory ----
        [Fact]
        public async Task MemoryChannel_roundtrip()
        {
            await _cat.SetMemoryChannelAsync(17);
            Assert.Equal(17, await _cat.GetMemoryChannelAsync());
        }

        [Fact]
        public async Task ReadMemory_returns_channel_and_frequency()
        {
            await _cat.SetVfoAFrequencyAsync(10_120_000);
            var info = await _cat.ReadMemoryAsync(3);
            Assert.Equal(3, info.MemoryChannel);
            Assert.Equal(10_120_000, info.FrequencyHz);
        }

        // ---- Power / TX ----
        [Fact]
        public async Task Power_roundtrip()
        {
            await _cat.SetPowerAsync(false);
            Assert.False(await _cat.GetPowerAsync());
            await _cat.SetPowerAsync(true);
            Assert.True(await _cat.GetPowerAsync());
        }

        [Fact]
        public async Task TxPower_roundtrip()
        {
            await _cat.SetTxPowerAsync(25);
            Assert.Equal(25, await _cat.GetTxPowerAsync());
        }

        [Fact]
        public async Task Split_roundtrip()
        {
            await _cat.SetSplitAsync(true);
            Assert.True(await _cat.GetSplitAsync());
        }

        // ---- Audio ----
        [Fact]
        public async Task Audio_levels_roundtrip()
        {
            await _cat.SetAfGainAsync(120);
            await _cat.SetRfGainAsync(25);          // real RG range is 0-30
            await _cat.SetMicGainAsync(45);
            await _cat.SetMonitorLevelAsync(30);
            await _cat.SetSqlLevelAsync(15);

            Assert.Equal(120, await _cat.GetAfGainAsync());
            Assert.Equal(25,  await _cat.GetRfGainAsync());
            Assert.Equal(45,  await _cat.GetMicGainAsync());
            Assert.Equal(30,  await _cat.GetMonitorLevelAsync());
            Assert.Equal(15,  await _cat.GetSqlLevelAsync());
        }

        // ---- RF / antenna ----
        [Fact]
        public async Task RfAttenuator_roundtrip()
        {
            await _cat.SetRfAttenuatorAsync(true);
            Assert.True(await _cat.GetRfAttenuatorAsync());
            await _cat.SetRfAttenuatorAsync(false);
            Assert.False(await _cat.GetRfAttenuatorAsync());
        }

        [Fact]
        public async Task Preamp_roundtrip()
        {
            await _cat.SetPreampAsync(true);
            Assert.True(await _cat.GetPreampAsync());
        }

        [Fact]
        public async Task Tuner_roundtrip()
        {
            await _cat.SetTunerStateAsync(TunerState.On);
            Assert.Equal(TunerState.On, await _cat.GetTunerStateAsync());
        }

        // ---- DSP / filters ----
        [Fact]
        public async Task Agc_roundtrip()
        {
            await _cat.SetAgcModeAsync(AgcMode.Slow);
            Assert.Equal(AgcMode.Slow, await _cat.GetAgcModeAsync());
        }

        [Fact]
        public async Task NoiseReduction_roundtrip()
        {
            await _cat.SetNoiseReductionAsync(true);
            await _cat.SetNoiseReductionLevelAsync(7);
            Assert.True(await _cat.GetNoiseReductionAsync());
            Assert.Equal(7, await _cat.GetNoiseReductionLevelAsync());
        }

        [Fact]
        public async Task NoiseBlanker_roundtrip()
        {
            await _cat.SetNoiseBlankerAsync(true);
            await _cat.SetNoiseBlankerLevelAsync(5);
            Assert.True(await _cat.GetNoiseBlankerAsync());
            Assert.Equal(5, await _cat.GetNoiseBlankerLevelAsync());
        }

        [Fact]
        public async Task AutoNotch_roundtrip()
        {
            await _cat.SetAutoNotchAsync(true);
            Assert.True(await _cat.GetAutoNotchAsync());
        }

        [Fact]
        public async Task ManualNotch_roundtrip()
        {
            await _cat.SetManualNotchAsync(true, 250);
            var (on, freq) = await _cat.GetManualNotchAsync();
            Assert.True(on);
            Assert.Equal(250, freq);
        }

        [Fact]
        public async Task IfShift_roundtrip()
        {
            await _cat.SetIfShiftAsync(true, -200);
            var (on, shift) = await _cat.GetIfShiftAsync();
            Assert.True(on);
            Assert.Equal(-200, shift);
        }

        [Fact]
        public async Task Bandwidth_roundtrip()
        {
            await _cat.SetBandwidthAsync(12);
            Assert.Equal(12, await _cat.GetBandwidthAsync());
        }

        [Fact]
        public async Task Contour_roundtrip()
        {
            await _cat.SetContourAsync(true, 1500);
            var (on, frequency) = await _cat.GetContourAsync();
            Assert.True(on);
            Assert.Equal(1500, frequency);
        }

        // ---- CW ----
        [Fact]
        public async Task Cw_settings_roundtrip()
        {
            await _cat.SetKeySpeedAsync(28);
            await _cat.SetKeyPitchAsync(7);
            await _cat.SetBreakInModeAsync(BreakInMode.FullBreakIn);
            await _cat.SetSemiBreakInDelayAsync(300);
            await _cat.SetCwSpotAsync(true);
            await _cat.SetKeyerAsync(true);

            Assert.Equal(28, await _cat.GetKeySpeedAsync());
            Assert.Equal(7,  await _cat.GetKeyPitchAsync());
            Assert.Equal(BreakInMode.FullBreakIn, await _cat.GetBreakInModeAsync());
            Assert.Equal(300, await _cat.GetSemiBreakInDelayAsync());
            Assert.True(await _cat.GetCwSpotAsync());
            Assert.True(await _cat.GetKeyerAsync());
        }

        [Fact]
        public async Task KeyerMemory_roundtrip()
        {
            await _cat.SetKeyerMemoryAsync(2, "CQ DE TEST");
            Assert.Equal("CQ DE TEST", await _cat.GetKeyerMemoryAsync(2));
        }

        // ---- VOX ----
        [Fact]
        public async Task Vox_settings_roundtrip()
        {
            await _cat.SetVoxAsync(true);
            await _cat.SetVoxGainAsync(60);
            await _cat.SetVoxDelayAsync(500);

            Assert.True(await _cat.GetVoxAsync());
            Assert.Equal(60, await _cat.GetVoxGainAsync());
            Assert.Equal(500, await _cat.GetVoxDelayAsync());
        }

        // ---- Speech processor ----
        [Fact]
        public async Task SpeechProcessor_roundtrip()
        {
            await _cat.SetSpeechProcessorAsync(true);
            await _cat.SetSpeechProcessorLevelAsync(35);
            Assert.True(await _cat.GetSpeechProcessorAsync());
            Assert.Equal(35, await _cat.GetSpeechProcessorLevelAsync());
        }

        // ---- Clarifier ----
        [Fact]
        public async Task Clarifier_roundtrip()
        {
            await _cat.SetClarifierAsync(true, 150);
            var (on, offset) = await _cat.GetClarifierAsync();
            Assert.True(on);
            Assert.Equal(150, offset);
        }

        // ---- CTCSS / repeater ----
        [Fact]
        public async Task Ctcss_roundtrip()
        {
            await _cat.SetCtcssAsync(true);
            await _cat.SetCtcssDcsNumberAsync(11);
            await _cat.SetRepeaterShiftAsync(RepeaterShift.Plus);

            Assert.True(await _cat.GetCtcssAsync());
            Assert.Equal(11, await _cat.GetCtcssDcsNumberAsync());
            Assert.Equal(RepeaterShift.Plus, await _cat.GetRepeaterShiftAsync());
        }

        // ---- Scan ----
        [Fact]
        public async Task Scan_roundtrip()
        {
            await _cat.SetScanModeAsync(ScanMode.Up);
            Assert.Equal(ScanMode.Up, await _cat.GetScanModeAsync());
        }

        // ---- Display / UI ----
        [Fact]
        public async Task Display_settings_roundtrip()
        {
            await _cat.SetDimmerAsync(new DimmerSettings(7, 8, 9, 10));
            await _cat.SetLockAsync(true);
            await _cat.SetFastStepAsync(true);
            await _cat.SetAutoInformationAsync(true);

            Assert.Equal(new DimmerSettings(7, 8, 9, 10), await _cat.GetDimmerAsync());
            Assert.True(await _cat.GetLockAsync());
            Assert.True(await _cat.GetFastStepAsync());
            Assert.True(await _cat.GetAutoInformationAsync());
        }

        // ---- Status / read-only telemetry ----
        [Fact]
        public async Task RadioInfo_reflects_state()
        {
            await _cat.SetVfoAFrequencyAsync(18_100_000);
            await _cat.SetModeAsync(OperatingMode.CW);
            await _cat.SetMemoryChannelAsync(5);
            await _cat.SetSplitAsync(true);

            var info = await _cat.GetRadioInfoAsync();
            Assert.Equal(18_100_000, info.FrequencyHz);
            Assert.Equal(OperatingMode.CW, info.Mode);
            Assert.Equal(5, info.MemoryChannel);
            Assert.True(info.SplitActive);
        }

        [Fact]
        public async Task RadioId_is_FT891_identifier()
        {
            Assert.Equal("0650", await _cat.GetRadioIdAsync());
        }

        [Fact]
        public async Task OppositeVfo_reflects_vfo_b()
        {
            await _cat.SetVfoBFrequencyAsync(3_650_000);
            var info = await _cat.GetOppositeVfoInfoAsync();
            Assert.Equal(3_650_000, info.FrequencyHz);
        }

        [Fact]
        public async Task SMeter_and_meter_and_busy_read_back()
        {
            Assert.True(await _cat.GetSMeterAsync() >= 0);
            var meter = await _cat.ReadMeterAsync(MeterType.Signal);
            Assert.Equal(MeterType.Signal, meter.Type);
            Assert.Equal(100, meter.Value);
            Assert.False(await _cat.GetBusyAsync());
        }

        // ---- Real-radio behaviour: rejected frames answer "?;" ----
        [Fact]
        public async Task Unknown_command_is_rejected_with_question_mark()
        {
            using (var probe = new FT891Cat(new TcpCatTransport("127.0.0.1", _server.Port, timeoutMs: 400)))
            {
                probe.Connect();
                // ZQ is not a known prefix -> the radio answers "?;" -> the
                // engine surfaces a rejection.
                var ex = await Assert.ThrowsAsync<FT891Exception>(() => probe.SendRawCommandAsync("ZQ;", 4));
                Assert.Contains("ZQ;", ex.Message);
                Assert.Contains("rejected", ex.Message);
            }
        }

        [Fact]
        public async Task Wrong_byte_count_is_rejected_with_question_mark()
        {
            using (var probe = new FT891Cat(new TcpCatTransport("127.0.0.1", _server.Port, timeoutMs: 400)))
            {
                probe.Connect();
                // MD frames are 5 bytes; an over-long 7-byte frame is rejected.
                var ex = await Assert.ThrowsAsync<FT891Exception>(() => probe.SendRawCommandAsync("MD0123;", 5));
                Assert.Contains("MD0123;", ex.Message);
                Assert.Contains("rejected", ex.Message);
            }
        }

        // ---- TX / clarifier state ----
        [Fact]
        public async Task Transmit_state_reads_via_TX()
        {
            Assert.False(await _cat.IsTransmittingAsync());
            await _cat.SetMoxAsync(true);
            Assert.True(await _cat.IsTransmittingAsync());
            await _cat.SetMoxAsync(false);
            Assert.False(await _cat.IsTransmittingAsync());
        }
    }
}
