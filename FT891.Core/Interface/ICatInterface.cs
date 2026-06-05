using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Interface
    // -----------------------------------------------------------------
    public interface ICatInterface : IDisposable
    {
        void Connect();
        void Disconnect();
        bool IsConnected { get; }

        /// <summary>
        /// Minimum gap, in milliseconds, enforced between consecutive CAT
        /// commands — the radio is slower than the library, and command
        /// bursts (e.g. polling loops) can outrun it. Default 10; 0 disables.
        /// </summary>
        int InterCommandDelayMs { get; set; }

        /// <summary>
        /// Connects (if needed) and calibrates <see cref="InterCommandDelayMs"/>
        /// against the attached radio: times a burst of <c>ID;</c> round-trips
        /// and sets the delay to the average, rounded up, plus 1 ms for smooth
        /// operation. Returns the delay it settled on.
        /// </summary>
        Task<int> InitializeLibraryAsync(int samples = 10);

        /// <summary>
        /// Runs every read command against the radio and reports one
        /// <c>(Function, Result)</c> entry each — <c>"PASS"</c> or
        /// <c>"FAIL — ExceptionType: message"</c> — so the list can be
        /// iterated to show exactly which calls aren't working. Read-only:
        /// never keys the transmitter or changes the radio's state.
        /// </summary>
        Task<List<(string Function, string Result)>> RunDiagnosticAsync();

        Task<long>          GetVfoAFrequencyAsync();
        Task                SetVfoAFrequencyAsync(long hz);
        Task<long>          GetVfoBFrequencyAsync();
        Task                SetVfoBFrequencyAsync(long hz);
        Task                CopyVfoAToVfoBAsync();
        Task                CopyVfoBToVfoAAsync();
        Task                SwapVfosAsync();
        Task                BandUpAsync();
        Task                BandDownAsync();
        Task                SelectBandAsync(BandSelect band);
        Task                FrequencyUpAsync();
        Task                FrequencyDownAsync();
        Task                ZeroInAsync();

        Task<OperatingMode> GetModeAsync();
        Task                SetModeAsync(OperatingMode mode);

        Task<int>           GetMemoryChannelAsync();
        Task                SetMemoryChannelAsync(int channel);
        Task                CopyVfoAToMemoryAsync();
        Task                CopyMemoryToVfoAAsync();
        Task                ChannelUpDownAsync(bool up);
        Task                WriteMemoryAsync(int ch, long hz, OperatingMode mode, string tag = "");
        Task<RadioInfo>     ReadMemoryAsync(int channel);
        Task                StoreToQuickMemoryBankAsync();
        Task                RecallQuickMemoryBankAsync();

        Task<bool>          IsTransmittingAsync();
        Task                SetMoxAsync(bool active);
        Task<bool>          GetSplitAsync();
        Task                SetSplitAsync(bool on);

        Task<bool>          GetPowerAsync();
        Task                SetPowerAsync(bool on);
        Task<int>           GetTxPowerAsync();
        Task                SetTxPowerAsync(int watts);

        Task<int>           GetAfGainAsync();
        Task                SetAfGainAsync(int level);
        Task<int>           GetRfGainAsync();
        Task                SetRfGainAsync(int level);
        Task<int>           GetMicGainAsync();
        Task                SetMicGainAsync(int level);
        Task<int>           GetSqlLevelAsync();
        Task                SetSqlLevelAsync(int level);
        Task<int>           GetMonitorLevelAsync();
        Task                SetMonitorLevelAsync(int level);

        Task<int>           GetRfAttenuatorAsync();
        Task                SetRfAttenuatorAsync(int db);
        Task<bool>          GetPreampAsync();
        Task                SetPreampAsync(bool on);
        Task<TunerState>    GetTunerStateAsync();
        Task                SetTunerStateAsync(TunerState state);

        Task<AgcMode>       GetAgcModeAsync();
        Task                SetAgcModeAsync(AgcMode mode);
        Task<bool>          GetNoiseReductionAsync();
        Task                SetNoiseReductionAsync(bool on);
        Task<int>           GetNoiseReductionLevelAsync();
        Task                SetNoiseReductionLevelAsync(int level);
        Task<bool>          GetNoiseBlankerAsync();
        Task                SetNoiseBlankerAsync(bool on);
        Task<int>           GetNoiseBlankerLevelAsync();
        Task                SetNoiseBlankerLevelAsync(int level);
        Task<bool>          GetAutoNotchAsync();
        Task                SetAutoNotchAsync(bool on);
        Task<(bool On, int Frequency)>       GetManualNotchAsync();
        Task                SetManualNotchAsync(bool on, int frequency);
        Task<(bool On, int Shift)>           GetIfShiftAsync();
        Task                SetIfShiftAsync(bool on, int shiftHz);
        Task<int>           GetBandwidthAsync();
        Task                SetBandwidthAsync(int index);
        Task<(bool On, int Level, int Bias)> GetContourAsync();
        Task                SetContourAsync(bool on, int level, int bias);

        Task<int>           GetKeySpeedAsync();
        Task                SetKeySpeedAsync(int wpm);
        Task<int>           GetKeyPitchAsync();
        Task                SetKeyPitchAsync(int index);
        Task<BreakInMode>   GetBreakInModeAsync();
        Task                SetBreakInModeAsync(BreakInMode mode);
        Task<int>           GetSemiBreakInDelayAsync();
        Task                SetSemiBreakInDelayAsync(int ms);
        Task<bool>          GetCwSpotAsync();
        Task                SetCwSpotAsync(bool on);
        Task<bool>          GetKeyerAsync();
        Task                SetKeyerAsync(bool on);
        Task                SendCwAsync(string text);
        Task<string>        GetKeyerMemoryAsync(int slot);
        Task                SetKeyerMemoryAsync(int slot, string msg);

        Task<bool>          GetVoxAsync();
        Task                SetVoxAsync(bool on);
        Task<int>           GetVoxGainAsync();
        Task                SetVoxGainAsync(int level);
        Task<int>           GetVoxDelayAsync();
        Task                SetVoxDelayAsync(int ms);

        Task<bool>          GetSpeechProcessorAsync();
        Task                SetSpeechProcessorAsync(bool on);
        Task<(int Input, int Output)> GetSpeechProcessorLevelAsync();
        Task                SetSpeechProcessorLevelAsync(int input, int output);

        Task<(bool On, int OffsetHz)> GetClarifierAsync();
        Task                SetClarifierAsync(bool on, int offsetHz);
        Task                ClarifierUpAsync(int steps);
        Task                ClarifierDownAsync(int steps);
        Task                ClarifierClearAsync();

        Task<bool>          GetCtcssAsync();
        Task                SetCtcssAsync(bool on);
        Task<int>           GetCtcssDcsNumberAsync();
        Task                SetCtcssDcsNumberAsync(int n);
        Task<int>           GetOffsetAsync();
        Task                SetOffsetAsync(int hz);

        Task<ScanMode>      GetScanModeAsync();
        Task                SetScanModeAsync(ScanMode mode);

        Task<int>           GetSMeterAsync();
        Task<MeterReading>  ReadMeterAsync(MeterType type);
        Task<bool>          GetBusyAsync();
        Task<RadioInfo>     GetRadioInfoAsync();
        Task<string>        GetRadioIdAsync();
        Task<RadioInfo>     GetOppositeVfoInfoAsync();

        Task<int>           GetDimmerAsync();
        Task                SetDimmerAsync(int level);
        Task<bool>          GetLockAsync();
        Task                SetLockAsync(bool on);
        Task<bool>          GetFastStepAsync();
        Task                SetFastStepAsync(bool on);
        Task<bool>          GetAutoInformationAsync();
        Task                SetAutoInformationAsync(bool on);

        Task                PlaybackAsync(int slot);
        Task                LoadMessageAsync(int slot);

        Task<string>        SendRawCommandAsync(string command, int expectedBytes = -1);
    }
}
