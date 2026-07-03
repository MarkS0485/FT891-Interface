using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Diagnostics   -   exercise every read command against the attached
    //  radio and report PASS / FAIL per function.
    // -----------------------------------------------------------------
    public sealed partial class FT891Cat
    {
        /// <inheritdoc/>
        public async Task<List<(string Function, string Result)>> RunDiagnosticAsync(
            CancellationToken cancellationToken = default)
        {
            var report = new List<(string Function, string Result)>();

            async Task Check(string function, Func<Task> call)
            {
                try
                {
                    await call().ConfigureAwait(false);
                    report.Add((function, "PASS"));
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    // Cancellation is excluded on purpose: it stops the run
                    // and propagates rather than logging dozens of false FAILs.
                    report.Add((function, $"FAIL  -  {ex.GetType().Name}: {ex.Message}"));
                }
            }

            // Identity / status
            await Check(nameof(GetRadioIdAsync),             () => GetRadioIdAsync(cancellationToken));
            await Check(nameof(GetRadioInfoAsync),           () => GetRadioInfoAsync(cancellationToken));
            await Check(nameof(GetOppositeVfoInfoAsync),     () => GetOppositeVfoInfoAsync(cancellationToken));
            await Check(nameof(GetBusyAsync),                () => GetBusyAsync(cancellationToken));
            await Check(nameof(IsTransmittingAsync),         () => IsTransmittingAsync(cancellationToken));

            // VFO / frequency / mode
            await Check(nameof(GetVfoAFrequencyAsync),       () => GetVfoAFrequencyAsync(cancellationToken));
            await Check(nameof(GetVfoBFrequencyAsync),       () => GetVfoBFrequencyAsync(cancellationToken));
            await Check(nameof(GetModeAsync),                () => GetModeAsync(cancellationToken));
            await Check(nameof(GetSplitAsync),               () => GetSplitAsync(cancellationToken));
            await Check(nameof(GetMemoryChannelAsync),       () => GetMemoryChannelAsync(cancellationToken));

            // Power
            await Check(nameof(GetPowerAsync),               () => GetPowerAsync(cancellationToken));
            await Check(nameof(GetTxPowerAsync),             () => GetTxPowerAsync(cancellationToken));

            // Audio
            await Check(nameof(GetAfGainAsync),              () => GetAfGainAsync(cancellationToken));
            await Check(nameof(GetRfGainAsync),              () => GetRfGainAsync(cancellationToken));
            await Check(nameof(GetMicGainAsync),             () => GetMicGainAsync(cancellationToken));
            await Check(nameof(GetSqlLevelAsync),            () => GetSqlLevelAsync(cancellationToken));
            await Check(nameof(GetMonitorLevelAsync),        () => GetMonitorLevelAsync(cancellationToken));

            // RF / antenna
            await Check(nameof(GetRfAttenuatorAsync),        () => GetRfAttenuatorAsync(cancellationToken));
            await Check(nameof(GetPreampAsync),              () => GetPreampAsync(cancellationToken));
            await Check(nameof(GetTunerStateAsync),          () => GetTunerStateAsync(cancellationToken));

            // DSP / filters
            await Check(nameof(GetAgcModeAsync),             () => GetAgcModeAsync(cancellationToken));
            await Check(nameof(GetNoiseReductionAsync),      () => GetNoiseReductionAsync(cancellationToken));
            await Check(nameof(GetNoiseReductionLevelAsync), () => GetNoiseReductionLevelAsync(cancellationToken));
            await Check(nameof(GetNoiseBlankerAsync),        () => GetNoiseBlankerAsync(cancellationToken));
            await Check(nameof(GetNoiseBlankerLevelAsync),   () => GetNoiseBlankerLevelAsync(cancellationToken));
            await Check(nameof(GetAutoNotchAsync),           () => GetAutoNotchAsync(cancellationToken));
            await Check(nameof(GetManualNotchAsync),         () => GetManualNotchAsync(cancellationToken));
            await Check(nameof(GetIfShiftAsync),             () => GetIfShiftAsync(cancellationToken));
            await Check(nameof(GetBandwidthAsync),           () => GetBandwidthAsync(cancellationToken));
            await Check(nameof(GetContourAsync),             () => GetContourAsync(cancellationToken));

            // CW / keyer
            await Check(nameof(GetKeySpeedAsync),            () => GetKeySpeedAsync(cancellationToken));
            await Check(nameof(GetKeyPitchAsync),            () => GetKeyPitchAsync(cancellationToken));
            await Check(nameof(GetBreakInModeAsync),         () => GetBreakInModeAsync(cancellationToken));
            await Check(nameof(GetSemiBreakInDelayAsync),    () => GetSemiBreakInDelayAsync(cancellationToken));
            await Check(nameof(GetCwSpotAsync),              () => GetCwSpotAsync(cancellationToken));
            await Check(nameof(GetKeyerAsync),               () => GetKeyerAsync(cancellationToken));
            await Check(nameof(GetKeyerMemoryAsync),         () => GetKeyerMemoryAsync(1, cancellationToken));

            // VOX / speech processor
            await Check(nameof(GetVoxAsync),                 () => GetVoxAsync(cancellationToken));
            await Check(nameof(GetVoxGainAsync),             () => GetVoxGainAsync(cancellationToken));
            await Check(nameof(GetVoxDelayAsync),            () => GetVoxDelayAsync(cancellationToken));
            await Check(nameof(GetSpeechProcessorAsync),     () => GetSpeechProcessorAsync(cancellationToken));
            await Check(nameof(GetSpeechProcessorLevelAsync),() => GetSpeechProcessorLevelAsync(cancellationToken));

            // Clarifier / CTCSS / scan
            await Check(nameof(GetClarifierAsync),           () => GetClarifierAsync(cancellationToken));
            await Check(nameof(GetCtcssAsync),               () => GetCtcssAsync(cancellationToken));
            await Check(nameof(GetCtcssDcsNumberAsync),      () => GetCtcssDcsNumberAsync(cancellationToken));
            await Check(nameof(GetRepeaterShiftAsync),       () => GetRepeaterShiftAsync(cancellationToken));
            await Check(nameof(GetScanModeAsync),            () => GetScanModeAsync(cancellationToken));

            // Meters
            await Check(nameof(GetSMeterAsync),              () => GetSMeterAsync(cancellationToken));
            await Check(nameof(ReadMeterAsync),              () => ReadMeterAsync(MeterType.Signal, cancellationToken));

            // Display / UI
            await Check(nameof(GetDimmerAsync),              () => GetDimmerAsync(cancellationToken));
            await Check(nameof(GetLockAsync),                () => GetLockAsync(cancellationToken));
            await Check(nameof(GetFastStepAsync),            () => GetFastStepAsync(cancellationToken));
            await Check(nameof(GetAutoInformationAsync),     () => GetAutoInformationAsync(cancellationToken));

            return report;
        }
    }
}
