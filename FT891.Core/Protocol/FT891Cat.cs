using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Implementation  —  every method is a one-liner parse on top of
    //  the single TransceiveAsync call.  No per-command read loops.
    // -----------------------------------------------------------------
    public sealed partial class FT891Cat : ICatInterface
    {
        private readonly CatSerialEngine _engine;

        public FT891Cat(CatSerialEngine engine) => _engine = engine;

        public FT891Cat(ICatTransport transport,
                        int interCommandDelayMs = CatSerialEngine.DefaultInterCommandDelayMs)
            : this(new CatSerialEngine(transport, interCommandDelayMs)) { }

        public FT891Cat(string portName, int baudRate = 38400, int timeoutMs = 2000,
                        int interCommandDelayMs = CatSerialEngine.DefaultInterCommandDelayMs)
            : this(new CatSerialEngine(portName, baudRate, timeoutMs, interCommandDelayMs)) { }

        public bool IsConnected  => _engine.IsConnected;
        public int  InterCommandDelayMs
        {
            get => _engine.InterCommandDelayMs;
            set => _engine.InterCommandDelayMs = value;
        }
        public void Connect()    => _engine.Connect();
        public void Disconnect() => _engine.Disconnect();
        public void Dispose()    => _engine.Dispose();

        /// <summary>
        /// Connects (if needed) and calibrates the inter-command pacing against
        /// the radio actually on the other end of the wire, instead of the
        /// one-size-fits-all 10 ms default: fires <paramref name="samples"/>
        /// timed <c>ID;</c> round-trips with pacing disabled, then sets
        /// <see cref="InterCommandDelayMs"/> to the average round-trip,
        /// rounded up, plus 1 ms for smooth operation. Returns the delay it
        /// settled on. If calibration fails the previous delay is restored.
        /// </summary>
        public async Task<int> InitializeLibraryAsync(int samples = 10)
        {
            if (!IsConnected) Connect();

            int previous = InterCommandDelayMs;
            InterCommandDelayMs = 0;                  // measure the radio, not our own pacing
            try
            {
                await Read("ID;");                    // warm-up — not timed

                samples = Math.Max(1, samples);
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < samples; i++)
                    await Read("ID;");
                sw.Stop();

                double averageMs = sw.Elapsed.TotalMilliseconds / samples;
                InterCommandDelayMs = (int)Math.Ceiling(averageMs) + 1;
                return InterCommandDelayMs;
            }
            catch
            {
                InterCommandDelayMs = previous;
                throw;
            }
        }

        // Two private aliases keep every method body razor-thin
        private Task         Set(string cmd)  => _engine.TransceiveAsync(cmd, 0);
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
               : Set($"MT{ch:D3}{hz:D9}0{(int)m:X1}000000{tag.PadRight(8).Substring(0, 8)};");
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
        public Task SetTxPowerAsync(int w)                   => Set($"PC{Num.Clamp(w, 5, 100):D3};");

        // Audio
        public async Task<int> GetAfGainAsync()              => int.Parse((await Read("AG0;")).Substring(3, 3));
        public Task SetAfGainAsync(int v)                    => Set($"AG0{Num.Clamp(v,0,255):D3};");
        public async Task<int> GetRfGainAsync()              => int.Parse((await Read("RG0;")).Substring(3, 3));
        public Task SetRfGainAsync(int v)                    => Set($"RG0{Num.Clamp(v,0,255):D3};");
        public async Task<int> GetMicGainAsync()             => int.Parse((await Read("MG;")).Substring(2, 3));
        public Task SetMicGainAsync(int v)                   => Set($"MG{Num.Clamp(v,0,255):D3};");
        public async Task<int> GetMonitorLevelAsync()        => int.Parse((await Read("ML;")).Substring(2, 3));
        public Task SetMonitorLevelAsync(int v)              => Set($"ML{Num.Clamp(v,0,255):D3};");
        public async Task<int> GetSqlLevelAsync()            => int.Parse((await Read("SQ0;")).Substring(3, 3));
        public Task SetSqlLevelAsync(int v)                  => Set($"SQ0{Num.Clamp(v,0,255):D3};");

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
        public Task SetNoiseReductionLevelAsync(int v)       => Set($"RL0{Num.Clamp(v,1,15):D2};");
        public async Task<bool> GetNoiseBlankerAsync()       => (await Read("NB0;"))[3] == '1';
        public Task SetNoiseBlankerAsync(bool on)            => Set($"NB0{(on ? 1 : 0)};");
        public async Task<int>  GetNoiseBlankerLevelAsync()  => int.Parse((await Read("NL0;")).Substring(3, 3));
        public Task SetNoiseBlankerLevelAsync(int v)         => Set($"NL0{Num.Clamp(v,1,10):D3};");
        public async Task<bool> GetAutoNotchAsync()          => (await Read("BC0;"))[3] == '1';
        public Task SetAutoNotchAsync(bool on)               => Set($"BC0{(on ? 1 : 0)};");
        public async Task<(bool On, int Frequency)> GetManualNotchAsync()
        {
            var r = await Read("BP0;");
            return (r[3] == '1', int.Parse(r.Substring(4, 4)));
        }
        public Task SetManualNotchAsync(bool on, int freq)   => Set($"BP0{(on?1:0)}{Num.Clamp(freq,1,3200):D4};");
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
        public Task SetKeySpeedAsync(int wpm)                => Set($"KS{Num.Clamp(wpm,4,60):D3};");
        public async Task<int>       GetKeyPitchAsync()      => int.Parse((await Read("KP;")).Substring(2, 2));
        public Task SetKeyPitchAsync(int index)              => Set($"KP{index:D2};");
        public async Task<BreakInMode> GetBreakInModeAsync() => (BreakInMode)int.Parse((await Read("BI;")).Substring(2, 1));
        public Task SetBreakInModeAsync(BreakInMode m)       => Set($"BI{(int)m};");
        public async Task<int> GetSemiBreakInDelayAsync()    => int.Parse((await Read("SD;")).Substring(2, 4));
        public Task SetSemiBreakInDelayAsync(int ms)         => Set($"SD{Num.Clamp(ms,1,2500):D4};");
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
        public async Task<string> GetKeyerMemoryAsync(int slot) => (await Read($"KM{Num.Clamp(slot,1,5)};")).Substring(3).TrimEnd(';').Trim();
        public Task SetKeyerMemoryAsync(int slot, string msg)   => Set($"KM{Num.Clamp(slot,1,5)}{msg.PadRight(50).Substring(0, 50)};");

        // VOX
        public async Task<bool> GetVoxAsync()                => (await Read("VX;"))[2] == '1';
        public Task SetVoxAsync(bool on)                     => Set($"VX{(on?1:0)};");
        public async Task<int>  GetVoxGainAsync()            => int.Parse((await Read("VG;")).Substring(2, 3));
        public Task SetVoxGainAsync(int v)                   => Set($"VG{Num.Clamp(v,0,100):D3};");
        public async Task<int>  GetVoxDelayAsync()           => int.Parse((await Read("VD;")).Substring(2, 4));
        public Task SetVoxDelayAsync(int ms)                 => Set($"VD{Num.Clamp(ms,0,3000):D4};");

        // Speech processor
        public async Task<bool> GetSpeechProcessorAsync()   => (await Read("PR0;"))[3] == '1';
        public Task SetSpeechProcessorAsync(bool on)        => Set($"PR0{(on?1:0)};");
        public async Task<(int Input, int Output)> GetSpeechProcessorLevelAsync()
        {
            var r = await Read("PL;");
            return (int.Parse(r.Substring(2, 3)), int.Parse(r.Substring(5, 3)));
        }
        public Task SetSpeechProcessorLevelAsync(int inp, int outp) => Set($"PL{Num.Clamp(inp,0,100):D3}{Num.Clamp(outp,0,100):D3};");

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
        public Task SetCtcssDcsNumberAsync(int n)            => Set($"CN0{Num.Clamp(n,0,49):D2};");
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
        public Task SetDimmerAsync(int v)                    => Set($"DA0{Num.Clamp(v,0,15)};");
        public async Task<bool> GetLockAsync()               => (await Read("LK;"))[2] == '1';
        public Task SetLockAsync(bool on)                    => Set($"LK{(on?1:0)};");
        public async Task<bool> GetFastStepAsync()           => (await Read("FS;"))[2] == '1';
        public Task SetFastStepAsync(bool on)                => Set($"FS{(on?1:0)};");
        public async Task<bool> GetAutoInformationAsync()    => (await Read("AI;"))[2] == '1';
        public Task SetAutoInformationAsync(bool on)         => Set($"AI{(on?1:0)};");

        // Playback
        public Task PlaybackAsync(int slot)                  => Set($"PB0{Num.Clamp(slot,1,5)};");
        public Task LoadMessageAsync(int slot)               => Set($"LM0{Num.Clamp(slot,1,5)};");

        // Raw
        public Task<string> SendRawCommandAsync(string cmd, int expectedBytes = -1)
            => _engine.TransceiveAsync(cmd, expectedBytes);
    }
}
