using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Diagnostics  —  exercise every read command against the attached
    //  radio and report PASS / FAIL per function.
    // -----------------------------------------------------------------
    public sealed partial class FT891Cat
    {
        /// <summary>
        /// Runs every read command in the interface against the radio, in
        /// sequence, and reports one <c>(Function, Result)</c> entry each —
        /// <c>"PASS"</c>, or <c>"FAIL — ExceptionType: message"</c> — so the
        /// list can be iterated to show exactly which calls aren't working.
        /// Read-only on purpose: a diagnostic must never key the transmitter
        /// or change the radio's state. (ReadMemoryAsync is excluded — it
        /// fails legitimately on an unprogrammed channel, which would read
        /// as a false alarm.)
        /// </summary>
        public async Task<List<(string Function, string Result)>> RunDiagnosticAsync()
        {
            var report = new List<(string Function, string Result)>();

            async Task Check(string function, Func<Task> call)
            {
                try
                {
                    await call().ConfigureAwait(false);
                    report.Add((function, "PASS"));
                }
                catch (Exception ex)
                {
                    report.Add((function, $"FAIL — {ex.GetType().Name}: {ex.Message}"));
                }
            }

            // Identity / status
            await Check(nameof(GetRadioIdAsync),             () => GetRadioIdAsync());
            await Check(nameof(GetRadioInfoAsync),           () => GetRadioInfoAsync());
            await Check(nameof(GetOppositeVfoInfoAsync),     () => GetOppositeVfoInfoAsync());
            await Check(nameof(GetBusyAsync),                () => GetBusyAsync());
            await Check(nameof(IsTransmittingAsync),         () => IsTransmittingAsync());

            // VFO / frequency / mode
            await Check(nameof(GetVfoAFrequencyAsync),       () => GetVfoAFrequencyAsync());
            await Check(nameof(GetVfoBFrequencyAsync),       () => GetVfoBFrequencyAsync());
            await Check(nameof(GetModeAsync),                () => GetModeAsync());
            await Check(nameof(GetSplitAsync),               () => GetSplitAsync());
            await Check(nameof(GetMemoryChannelAsync),       () => GetMemoryChannelAsync());

            // Power
            await Check(nameof(GetPowerAsync),               () => GetPowerAsync());
            await Check(nameof(GetTxPowerAsync),             () => GetTxPowerAsync());

            // Audio
            await Check(nameof(GetAfGainAsync),              () => GetAfGainAsync());
            await Check(nameof(GetRfGainAsync),              () => GetRfGainAsync());
            await Check(nameof(GetMicGainAsync),             () => GetMicGainAsync());
            await Check(nameof(GetSqlLevelAsync),            () => GetSqlLevelAsync());
            await Check(nameof(GetMonitorLevelAsync),        () => GetMonitorLevelAsync());

            // RF / antenna
            await Check(nameof(GetRfAttenuatorAsync),        () => GetRfAttenuatorAsync());
            await Check(nameof(GetPreampAsync),              () => GetPreampAsync());
            await Check(nameof(GetTunerStateAsync),          () => GetTunerStateAsync());

            // DSP / filters
            await Check(nameof(GetAgcModeAsync),             () => GetAgcModeAsync());
            await Check(nameof(GetNoiseReductionAsync),      () => GetNoiseReductionAsync());
            await Check(nameof(GetNoiseReductionLevelAsync), () => GetNoiseReductionLevelAsync());
            await Check(nameof(GetNoiseBlankerAsync),        () => GetNoiseBlankerAsync());
            await Check(nameof(GetNoiseBlankerLevelAsync),   () => GetNoiseBlankerLevelAsync());
            await Check(nameof(GetAutoNotchAsync),           () => GetAutoNotchAsync());
            await Check(nameof(GetManualNotchAsync),         () => GetManualNotchAsync());
            await Check(nameof(GetIfShiftAsync),             () => GetIfShiftAsync());
            await Check(nameof(GetBandwidthAsync),           () => GetBandwidthAsync());
            await Check(nameof(GetContourAsync),             () => GetContourAsync());

            // CW / keyer
            await Check(nameof(GetKeySpeedAsync),            () => GetKeySpeedAsync());
            await Check(nameof(GetKeyPitchAsync),            () => GetKeyPitchAsync());
            await Check(nameof(GetBreakInModeAsync),         () => GetBreakInModeAsync());
            await Check(nameof(GetSemiBreakInDelayAsync),    () => GetSemiBreakInDelayAsync());
            await Check(nameof(GetCwSpotAsync),              () => GetCwSpotAsync());
            await Check(nameof(GetKeyerAsync),               () => GetKeyerAsync());
            await Check(nameof(GetKeyerMemoryAsync),         () => GetKeyerMemoryAsync(1));

            // VOX / speech processor
            await Check(nameof(GetVoxAsync),                 () => GetVoxAsync());
            await Check(nameof(GetVoxGainAsync),             () => GetVoxGainAsync());
            await Check(nameof(GetVoxDelayAsync),            () => GetVoxDelayAsync());
            await Check(nameof(GetSpeechProcessorAsync),     () => GetSpeechProcessorAsync());
            await Check(nameof(GetSpeechProcessorLevelAsync),() => GetSpeechProcessorLevelAsync());

            // Clarifier / CTCSS / scan
            await Check(nameof(GetClarifierAsync),           () => GetClarifierAsync());
            await Check(nameof(GetCtcssAsync),               () => GetCtcssAsync());
            await Check(nameof(GetCtcssDcsNumberAsync),      () => GetCtcssDcsNumberAsync());
            await Check(nameof(GetOffsetAsync),              () => GetOffsetAsync());
            await Check(nameof(GetScanModeAsync),            () => GetScanModeAsync());

            // Meters
            await Check(nameof(GetSMeterAsync),              () => GetSMeterAsync());
            await Check(nameof(ReadMeterAsync),              () => ReadMeterAsync(MeterType.Signal));

            // Display / UI
            await Check(nameof(GetDimmerAsync),              () => GetDimmerAsync());
            await Check(nameof(GetLockAsync),                () => GetLockAsync());
            await Check(nameof(GetFastStepAsync),            () => GetFastStepAsync());
            await Check(nameof(GetAutoInformationAsync),     () => GetAutoInformationAsync());

            return report;
        }
    }
}
