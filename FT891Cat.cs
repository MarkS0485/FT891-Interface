using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace YaesuFT891
{
    public enum OperatingMode
    {
        LSB = 1, USB = 2, CW = 3, FM = 4, AM = 5,
        RTTY_LSB = 6, CW_R = 7, DATA_LSB = 8,
        RTTY_USB = 9, DATA_FM = 0xA, FM_N = 0xB,
        DATA_USB = 0xC, AM_N = 0xD, C4FM = 0xE
    }

    public enum AgcMode    { Off = 0, Fast = 1, Mid = 2, Slow = 3, Auto = 4 }
    public enum MeterType  { Signal = 1, Center = 2, SWR = 3, ALC = 4, Power = 5, Comp = 6, ID = 7 }
    public enum TunerState { Off = 0, On = 1, Start = 2 }
    public enum ScanMode   { Off = 0, Up = 1, Down = 2 }
    public enum BreakInMode{ Off = 0, SemiBreakIn = 1, FullBreakIn = 2 }
    public enum BandSelect
    {
        Band160m = 0, Band80m = 1, Band60m = 2, Band40m = 3,
        Band30m  = 4, Band20m = 5, Band17m = 6, Band15m = 7,
        Band12m  = 8, Band10m = 9, Band6m  = 10, GeneralCoverage = 11
    }

    public record RadioInfo(
        long          FrequencyHz,
        OperatingMode Mode,
        bool          IsTransmitting,
        int           SMeter,
        bool          SplitActive,
        int           MemoryChannel
    );

    public record MeterReading(MeterType Type, int Value);

    // -----------------------------------------------------------------
    //  Response-length table
    //
    //  This is the ONLY place that encodes per-command knowledge.
    //  Every entry is:  2-char command key  ->  total bytes returned
    //  including the 2-char prefix and the trailing semicolon.
    //
    //  e.g. "FA014250000;"  = 2 + 9 + 1 = 13 bytes
    // -----------------------------------------------------------------
    internal static class CatSpec
    {
        public static readonly IReadOnlyDictionary<string, int> ResponseLength =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "FA", 13 }, { "FB", 13 },          // 9-digit frequency
            { "MD",  5 },                         // 0 + 1 hex mode digit
            { "MC",  6 },                         // 3-digit channel
            { "MR", 28 },                         // full memory block
            { "PC",  6 }, { "AG",  7 },
            { "RG",  7 }, { "MG",  6 },
            { "ML",  6 }, { "SQ",  7 },
            { "RA",  5 }, { "PA",  5 },
            { "AC",  7 },
            { "GT",  5 }, { "NR",  5 },
            { "RL",  6 }, { "NB",  5 },
            { "NL",  7 }, { "BC",  5 },
            { "BP",  9 }, { "IS",  9 },
            { "SH",  6 }, { "CO", 11 },
            { "KS",  6 }, { "KP",  5 },
            { "BI",  4 }, { "SD",  7 },
            { "CS",  4 }, { "KR",  4 },
            { "KM", 55 },
            { "VX",  4 }, { "VG",  6 }, { "VD",  7 },
            { "PR",  5 }, { "PL",  9 },
            { "CF", 10 },
            { "CT",  5 }, { "CN",  6 }, { "OS", 12 },
            { "SC",  4 },
            { "SM",  8 }, { "RM",  7 },
            { "BY",  4 }, { "IF", 30 },
            { "ID",  7 }, { "OI", 30 }, { "RS",  4 },
            { "DA",  5 }, { "LK",  4 }, { "FS",  4 },
            { "TS",  8 }, { "MS",  4 },
            { "AI",  4 }, { "UL",  4 },
            { "ST",  4 }, { "PS",  4 },
            { "NA",  5 },
        };
    }

    // -----------------------------------------------------------------
    //  Serial engine  —  single Transmit / single Receive
    // -----------------------------------------------------------------
    public sealed class CatSerialEngine : IDisposable
    {
        private readonly SerialPort    _port;
        private readonly SemaphoreSlim _lock = new(1, 1);

        public bool IsConnected => _port.IsOpen;

        public CatSerialEngine(string portName, int baudRate = 38400, int timeoutMs = 2000)
        {
            _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.Two)
            {
                ReadTimeout  = timeoutMs,
                WriteTimeout = timeoutMs,
                Encoding     = Encoding.ASCII
            };
        }

        public void Connect()    { if (!_port.IsOpen) _port.Open(); }
        public void Disconnect() { if  (_port.IsOpen) _port.Close(); }
        public void Dispose()    => _port.Dispose();

        /// <summary>
        /// Send <paramref name="command"/> and read back exactly the number of bytes
        /// the CAT spec says that command returns.
        /// Pass expectedBytes = 0 for set-only commands that produce no response.
        /// When expectedBytes is omitted (or -1) it is looked up from CatSpec.
        /// </summary>
        public async Task<string> TransceiveAsync(string command, int expectedBytes = -1)
        {
            if (!command.EndsWith(';'))
                command += ";";

            if (expectedBytes < 0)
            {
                string key = command.Length >= 2 ? command[..2].ToUpper() : "";
                expectedBytes = CatSpec.ResponseLength.TryGetValue(key, out int n) ? n : 0;
            }

            await _lock.WaitAsync();
            try
            {
                if (!_port.IsOpen)
                    throw new InvalidOperationException("Port not open. Call Connect() first.");

                _port.DiscardInBuffer();
                _port.Write(command);

                if (expectedBytes == 0)
                    return string.Empty;

                // Read exactly expectedBytes — count-driven, not delimiter-driven
                var buffer    = new byte[expectedBytes];
                int totalRead = 0;
                while (totalRead < expectedBytes)
                {
                    int n = _port.Read(buffer, totalRead, expectedBytes - totalRead);
                    if (n == 0)
                        throw new TimeoutException(
                            $"Timeout after {totalRead}/{expectedBytes} bytes for '{command}'");
                    totalRead += n;
                }

                return Encoding.ASCII.GetString(buffer);
            }
            finally { _lock.Release(); }
        }
    }

    // -----------------------------------------------------------------
    //  Interface
    // -----------------------------------------------------------------
    public interface ICatInterface : IDisposable
    {
        void Connect();
        void Disconnect();
        bool IsConnected { get; }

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

    // -----------------------------------------------------------------
    //  Implementation  —  every method is a one-liner parse on top of
    //  the single TransceiveAsync call.  No per-command read loops.
    // -----------------------------------------------------------------
    public sealed class FT891Cat : ICatInterface
    {
        private readonly CatSerialEngine _engine;

        public FT891Cat(string portName, int baudRate = 38400, int timeoutMs = 2000)
            => _engine = new CatSerialEngine(portName, baudRate, timeoutMs);

        public bool IsConnected  => _engine.IsConnected;
        public void Connect()    => _engine.Connect();
        public void Disconnect() => _engine.Disconnect();
        public void Dispose()    => _engine.Dispose();

        // Two private aliases keep every method body razor-thin
        private Task        Set(string cmd)  => _engine.TransceiveAsync(cmd, 0);
        private Task<string> Read(string cmd) => _engine.TransceiveAsync(cmd);

        // VFO / Frequency
        public async Task<long> GetVfoAFrequencyAsync()      => long.Parse((await Read("FA;")).Substring(2, 9));
        public Task SetVfoAFrequencyAsync(long hz)           => Set($"FA{hz:D9};");
        public async Task<long> GetVfoBFrequencyAsync()      => long.Parse((await Read("FB;")).Substring(2, 9));
        public Task SetVfoBFrequencyAsync(long hz)           => Set($"FB{hz:D9};");
        public Task CopyVfoAToVfoBAsync()                    => Set("AB;");
        public Task CopyVfoBToVfoAAsync()                    => Set("BA;");
        public Task SwapVfosAsync()                          => Set("SV;");
        public Task BandUpAsync()                            => Set("BU;");
        public Task BandDownAsync()                          => Set("BD;");
        public Task FrequencyUpAsync()                       => Set("UP;");
        public Task FrequencyDownAsync()                     => Set("DN;");
        public Task ZeroInAsync()                            => Set("ZI;");
        public Task SelectBandAsync(BandSelect b)            => Set($"BS{(int)b:D2};");

        // Mode
        public async Task<OperatingMode> GetModeAsync()      => (OperatingMode)Convert.ToInt32((await Read("MD0;")).Substring(3, 1), 16);
        public Task SetModeAsync(OperatingMode m)            => Set($"MD0{(int)m:X1};");

        // Memory
        public async Task<int> GetMemoryChannelAsync()       => int.Parse((await Read("MC;")).Substring(2, 3));
        public Task SetMemoryChannelAsync(int ch)            => Set($"MC{ch:D3};");
        public Task CopyVfoAToMemoryAsync()                  => Set("AM;");
        public Task CopyMemoryToVfoAAsync()                  => Set("MA;");
        public Task ChannelUpDownAsync(bool up)              => Set($"CH{(up ? 1 : 0)};");
        public Task StoreToQuickMemoryBankAsync()            => Set("QI;");
        public Task RecallQuickMemoryBankAsync()             => Set("QR;");
        public Task WriteMemoryAsync(int ch, long hz, OperatingMode m, string tag = "")
            => string.IsNullOrEmpty(tag)
               ? Set($"MW{ch:D3}{hz:D9}0{(int)m:X1}000000;")
               : Set($"MT{ch:D3}{hz:D9}0{(int)m:X1}000000{tag.PadRight(8)[..8]};");
        public async Task<RadioInfo> ReadMemoryAsync(int ch)
        {
            var r = await Read($"MR{ch:D3};");
            return new RadioInfo(long.Parse(r.Substring(5, 9)),
                                 (OperatingMode)Convert.ToInt32(r.Substring(15, 1), 16),
                                 false, 0, false, ch);
        }

        // TX / PTT
        public async Task<bool> IsTransmittingAsync()        => (await GetRadioInfoAsync()).IsTransmitting;
        public Task SetMoxAsync(bool on)                     => Set($"MX{(on ? 1 : 0)};");
        public async Task<bool> GetSplitAsync()              => (await Read("ST;"))[2] == '1';
        public Task SetSplitAsync(bool on)                   => Set($"ST{(on ? 1 : 0)};");

        // Power
        public async Task<bool> GetPowerAsync()              => (await Read("PS;"))[2] == '1';
        public Task SetPowerAsync(bool on)                   => Set($"PS{(on ? 1 : 0)};");
        public async Task<int>  GetTxPowerAsync()            => int.Parse((await Read("PC;")).Substring(2, 3));
        public Task SetTxPowerAsync(int w)                   => Set($"PC{Math.Clamp(w, 5, 100):D3};");

        // Audio
        public async Task<int> GetAfGainAsync()              => int.Parse((await Read("AG0;")).Substring(3, 3));
        public Task SetAfGainAsync(int v)                    => Set($"AG0{Math.Clamp(v,0,255):D3};");
        public async Task<int> GetRfGainAsync()              => int.Parse((await Read("RG0;")).Substring(3, 3));
        public Task SetRfGainAsync(int v)                    => Set($"RG0{Math.Clamp(v,0,255):D3};");
        public async Task<int> GetMicGainAsync()             => int.Parse((await Read("MG;")).Substring(2, 3));
        public Task SetMicGainAsync(int v)                   => Set($"MG{Math.Clamp(v,0,255):D3};");
        public async Task<int> GetMonitorLevelAsync()        => int.Parse((await Read("ML;")).Substring(2, 3));
        public Task SetMonitorLevelAsync(int v)              => Set($"ML{Math.Clamp(v,0,255):D3};");
        public async Task<int> GetSqlLevelAsync()            => int.Parse((await Read("SQ0;")).Substring(3, 3));
        public Task SetSqlLevelAsync(int v)                  => Set($"SQ0{Math.Clamp(v,0,255):D3};");

        // RF / Antenna
        public async Task<int>       GetRfAttenuatorAsync()  => int.Parse((await Read("RA;")).Substring(2, 2));
        public Task SetRfAttenuatorAsync(int db)             => Set($"RA{db:D2};");
        public async Task<bool>      GetPreampAsync()        => (await Read("PA0;"))[3] == '1';
        public Task SetPreampAsync(bool on)                  => Set($"PA0{(on ? 1 : 0)};");
        public async Task<TunerState> GetTunerStateAsync()   => (TunerState)int.Parse((await Read("AC;")).Substring(4, 1));
        public Task SetTunerStateAsync(TunerState s)         => Set($"AC00{(int)s};");

        // DSP / Filters
        public async Task<AgcMode> GetAgcModeAsync()         => (AgcMode)int.Parse((await Read("GT0;")).Substring(3, 1));
        public Task SetAgcModeAsync(AgcMode m)               => Set($"GT0{(int)m};");
        public async Task<bool> GetNoiseReductionAsync()     => (await Read("NR0;"))[3] == '1';
        public Task SetNoiseReductionAsync(bool on)          => Set($"NR0{(on ? 1 : 0)};");
        public async Task<int>  GetNoiseReductionLevelAsync()=> int.Parse((await Read("RL0;")).Substring(3, 2));
        public Task SetNoiseReductionLevelAsync(int v)       => Set($"RL0{Math.Clamp(v,1,15):D2};");
        public async Task<bool> GetNoiseBlankerAsync()       => (await Read("NB0;"))[3] == '1';
        public Task SetNoiseBlankerAsync(bool on)            => Set($"NB0{(on ? 1 : 0)};");
        public async Task<int>  GetNoiseBlankerLevelAsync()  => int.Parse((await Read("NL0;")).Substring(3, 3));
        public Task SetNoiseBlankerLevelAsync(int v)         => Set($"NL0{Math.Clamp(v,1,10):D3};");
        public async Task<bool> GetAutoNotchAsync()          => (await Read("BC0;"))[3] == '1';
        public Task SetAutoNotchAsync(bool on)               => Set($"BC0{(on ? 1 : 0)};");
        public async Task<(bool On, int Frequency)> GetManualNotchAsync()
        {
            var r = await Read("BP0;");
            return (r[3] == '1', int.Parse(r.Substring(4, 4)));
        }
        public Task SetManualNotchAsync(bool on, int freq)   => Set($"BP0{(on?1:0)}{Math.Clamp(freq,1,3200):D4};");
        public async Task<(bool On, int Shift)> GetIfShiftAsync()
        {
            var r = await Read("IS0;");
            return (r[3] == '1', (r[4] == '-' ? -1 : 1) * int.Parse(r.Substring(5, 4)));
        }
        public Task SetIfShiftAsync(bool on, int hz)         => Set($"IS0{(on?1:0)}{(hz>=0?"+":"-")}{Math.Abs(hz):D4};");
        public async Task<int> GetBandwidthAsync()           => int.Parse((await Read("SH0;")).Substring(3, 2));
        public Task SetBandwidthAsync(int index)             => Set($"SH0{index:D2};");
        public async Task<(bool On, int Level, int Bias)> GetContourAsync()
        {
            var r = await Read("CO0;");
            return (r[3] == '1', int.Parse(r.Substring(4, 4)), int.Parse(r.Substring(8, 4)));
        }
        public Task SetContourAsync(bool on, int level, int bias) => Set($"CO0{(on?1:0)}{level:D4}{bias:D4};");

        // CW
        public async Task<int>       GetKeySpeedAsync()      => int.Parse((await Read("KS;")).Substring(2, 3));
        public Task SetKeySpeedAsync(int wpm)                => Set($"KS{Math.Clamp(wpm,4,60):D3};");
        public async Task<int>       GetKeyPitchAsync()      => int.Parse((await Read("KP;")).Substring(2, 2));
        public Task SetKeyPitchAsync(int index)              => Set($"KP{index:D2};");
        public async Task<BreakInMode> GetBreakInModeAsync() => (BreakInMode)int.Parse((await Read("BI;")).Substring(2, 1));
        public Task SetBreakInModeAsync(BreakInMode m)       => Set($"BI{(int)m};");
        public async Task<int> GetSemiBreakInDelayAsync()    => int.Parse((await Read("SD;")).Substring(2, 4));
        public Task SetSemiBreakInDelayAsync(int ms)         => Set($"SD{Math.Clamp(ms,1,2500):D4};");
        public async Task<bool> GetCwSpotAsync()             => (await Read("CS;"))[2] == '1';
        public Task SetCwSpotAsync(bool on)                  => Set($"CS{(on?1:0)};");
        public async Task<bool> GetKeyerAsync()              => (await Read("KR;"))[2] == '1';
        public Task SetKeyerAsync(bool on)                   => Set($"KR{(on?1:0)};");
        public async Task SendCwAsync(string text)
        {
            text = text.ToUpper();
            for (int i = 0; i < text.Length; i += 24)
            {
                await Set($"KY{text.Substring(i, Math.Min(24, text.Length - i)).PadRight(24)};");
                await Task.Delay(50);
            }
        }
        public async Task<string> GetKeyerMemoryAsync(int slot) => (await Read($"KM{Math.Clamp(slot,1,5)};")).Substring(3).TrimEnd(';').Trim();
        public Task SetKeyerMemoryAsync(int slot, string msg)   => Set($"KM{Math.Clamp(slot,1,5)}{msg.PadRight(50)[..50]};");

        // VOX
        public async Task<bool> GetVoxAsync()                => (await Read("VX;"))[2] == '1';
        public Task SetVoxAsync(bool on)                     => Set($"VX{(on?1:0)};");
        public async Task<int>  GetVoxGainAsync()            => int.Parse((await Read("VG;")).Substring(2, 3));
        public Task SetVoxGainAsync(int v)                   => Set($"VG{Math.Clamp(v,0,100):D3};");
        public async Task<int>  GetVoxDelayAsync()           => int.Parse((await Read("VD;")).Substring(2, 4));
        public Task SetVoxDelayAsync(int ms)                 => Set($"VD{Math.Clamp(ms,0,3000):D4};");

        // Speech processor
        public async Task<bool> GetSpeechProcessorAsync()   => (await Read("PR0;"))[3] == '1';
        public Task SetSpeechProcessorAsync(bool on)        => Set($"PR0{(on?1:0)};");
        public async Task<(int Input, int Output)> GetSpeechProcessorLevelAsync()
        {
            var r = await Read("PL;");
            return (int.Parse(r.Substring(2, 3)), int.Parse(r.Substring(5, 3)));
        }
        public Task SetSpeechProcessorLevelAsync(int inp, int outp) => Set($"PL{Math.Clamp(inp,0,100):D3}{Math.Clamp(outp,0,100):D3};");

        // Clarifier
        public async Task<(bool On, int OffsetHz)> GetClarifierAsync()
        {
            var r = await Read("CF0;");
            return (r[3] == '1', (r[4] == '-' ? -1 : 1) * int.Parse(r.Substring(5, 4)));
        }
        public Task SetClarifierAsync(bool on, int hz)       => Set($"CF0{(on?1:0)}{(hz>=0?"+":"-")}{Math.Abs(hz):D4};");
        public Task ClarifierUpAsync(int steps)              => Set($"RU{steps:D4};");
        public Task ClarifierDownAsync(int steps)            => Set($"RD{steps:D4};");
        public Task ClarifierClearAsync()                    => Set("RC;");

        // CTCSS
        public async Task<bool> GetCtcssAsync()              => (await Read("CT0;"))[3] == '1';
        public Task SetCtcssAsync(bool on)                   => Set($"CT0{(on?1:0)};");
        public async Task<int>  GetCtcssDcsNumberAsync()     => int.Parse((await Read("CN0;")).Substring(3, 2));
        public Task SetCtcssDcsNumberAsync(int n)            => Set($"CN0{Math.Clamp(n,0,49):D2};");
        public async Task<int>  GetOffsetAsync()             => int.Parse((await Read("OS;")).Substring(2, 9));
        public Task SetOffsetAsync(int hz)                   => Set($"OS{hz:D9};");

        // Scan
        public async Task<ScanMode> GetScanModeAsync()       => (ScanMode)int.Parse((await Read("SC;")).Substring(2, 1));
        public Task SetScanModeAsync(ScanMode m)             => Set($"SC{(int)m};");

        // Meters / Status
        public async Task<int>  GetSMeterAsync()             => int.Parse((await Read("SM0;")).Substring(3, 4));
        public async Task<MeterReading> ReadMeterAsync(MeterType t)
        {
            var r = await Read($"RM{(int)t};");
            return new MeterReading(t, int.Parse(r.Substring(3, 3)));
        }
        public async Task<bool> GetBusyAsync()               => (await Read("BY;"))[2] == '1';
        public async Task<RadioInfo> GetRadioInfoAsync()
        {
            var r = await Read("IF;");
            return new RadioInfo(
                FrequencyHz:   long.Parse(r.Substring(2, 9)),
                Mode:          (OperatingMode)Convert.ToInt32(r.Substring(21, 1), 16),
                IsTransmitting: r[28] == '1',
                SMeter:        0,
                SplitActive:   r[32] == '1',
                MemoryChannel: int.Parse(r.Substring(17, 3))
            );
        }
        public async Task<string>   GetRadioIdAsync()        => (await Read("ID;")).Substring(2).TrimEnd(';');
        public async Task<RadioInfo> GetOppositeVfoInfoAsync()
        {
            var r = await Read("OI;");
            return new RadioInfo(long.Parse(r.Substring(2, 9)),
                                 (OperatingMode)Convert.ToInt32(r.Substring(21, 1), 16),
                                 false, 0, false, 0);
        }

        // Display / UI
        public async Task<int>  GetDimmerAsync()             => int.Parse((await Read("DA0;")).Substring(3, 1));
        public Task SetDimmerAsync(int v)                    => Set($"DA0{Math.Clamp(v,0,15)};");
        public async Task<bool> GetLockAsync()               => (await Read("LK;"))[2] == '1';
        public Task SetLockAsync(bool on)                    => Set($"LK{(on?1:0)};");
        public async Task<bool> GetFastStepAsync()           => (await Read("FS;"))[2] == '1';
        public Task SetFastStepAsync(bool on)                => Set($"FS{(on?1:0)};");
        public async Task<bool> GetAutoInformationAsync()    => (await Read("AI;"))[2] == '1';
        public Task SetAutoInformationAsync(bool on)         => Set($"AI{(on?1:0)};");

        // Playback
        public Task PlaybackAsync(int slot)                  => Set($"PB0{Math.Clamp(slot,1,5)};");
        public Task LoadMessageAsync(int slot)               => Set($"LM0{Math.Clamp(slot,1,5)};");

        // Raw
        public Task<string> SendRawCommandAsync(string cmd, int expectedBytes = -1)
            => _engine.TransceiveAsync(cmd, expectedBytes);
    }
}
