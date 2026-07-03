using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Implementation   -   every method is a one-liner parse on top of
    //  the single TransceiveAsync call.  No per-command read loops.
    // -----------------------------------------------------------------

    /// <summary>
    /// The standard <see cref="ICatInterface"/> implementation for the Yaesu
    /// FT-891. Every command is a thin parse on top of a single
    /// <see cref="CatSerialEngine.TransceiveAsync"/> round-trip; all runtime
    /// failures surface as <see cref="FT891Exception"/>.
    /// </summary>
    public sealed partial class FT891Cat : ICatInterface
    {
        private readonly CatSerialEngine _engine;

        /// <summary>Creates a client over an existing engine.</summary>
        /// <param name="engine">The engine to drive. Must not be null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public FT891Cat(CatSerialEngine engine)
            => _engine = engine ?? throw new ArgumentNullException(nameof(engine));

        /// <summary>
        /// Creates a client over an existing transport (serial, TCP, or a
        /// test double).
        /// </summary>
        /// <param name="transport">The transport to drive. Must not be null.</param>
        /// <param name="interCommandDelayMs">Initial value for <see cref="InterCommandDelayMs"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="transport"/> is null.</exception>
        public FT891Cat(ICatTransport transport,
                        int interCommandDelayMs = CatSerialEngine.DefaultInterCommandDelayMs)
            : this(new CatSerialEngine(
                       transport ?? throw new ArgumentNullException(nameof(transport)),
                       interCommandDelayMs)) { }

        /// <summary>Creates a client over a serial port on the given COM port.</summary>
        /// <param name="portName">Serial port name, e.g. <c>"COM3"</c>.</param>
        /// <param name="baudRate">Baud rate; must match the radio's CAT RATE menu setting. Default 38400.</param>
        /// <param name="timeoutMs">Read/write timeout in milliseconds. Default 2000.</param>
        /// <param name="interCommandDelayMs">Initial value for <see cref="InterCommandDelayMs"/>.</param>
        public FT891Cat(string portName, int baudRate = 38400, int timeoutMs = 2000,
                        int interCommandDelayMs = CatSerialEngine.DefaultInterCommandDelayMs)
            : this(new CatSerialEngine(portName, baudRate, timeoutMs, interCommandDelayMs)) { }

        /// <inheritdoc/>
        public bool IsConnected  => _engine.IsConnected;
        /// <inheritdoc/>
        public int  InterCommandDelayMs
        {
            get => _engine.InterCommandDelayMs;
            set => _engine.InterCommandDelayMs = value;
        }
        /// <inheritdoc/>
        public int  TimeoutRetryCount
        {
            get => _engine.TimeoutRetryCount;
            set => _engine.TimeoutRetryCount = value;
        }
        /// <inheritdoc/>
        public string LastCommand  => _engine.LastCommand;
        /// <inheritdoc/>
        public string LastResponse => _engine.LastResponse;
        /// <inheritdoc/>
        public byte[] LastResponseBytes() => _engine.LastResponseBytes();
        /// <inheritdoc/>
        public event Action<string> FrameSent
        {
            add    => _engine.FrameSent += value;
            remove => _engine.FrameSent -= value;
        }
        /// <inheritdoc/>
        public event Action<string> FrameReceived
        {
            add    => _engine.FrameReceived += value;
            remove => _engine.FrameReceived -= value;
        }
        /// <inheritdoc/>
        public void Connect()    => _engine.Connect();
        /// <inheritdoc/>
        public void Disconnect() => _engine.Disconnect();
        /// <summary>Disposes the underlying engine and transport. Never throws.</summary>
        public void Dispose()    => _engine.Dispose();

        /// <inheritdoc/>
        public async Task<int> InitializeLibraryAsync(int samples = 10,
                                                      CancellationToken cancellationToken = default)
        {
            if (!IsConnected) Connect();

            int previous = InterCommandDelayMs;
            InterCommandDelayMs = 0;                  // measure the radio, not our own pacing
            try
            {
                await Read("ID;", cancellationToken); // warm-up  -  not timed

                samples = Math.Max(1, samples);
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < samples; i++)
                    await Read("ID;", cancellationToken);
                sw.Stop();

                double averageMs = sw.Elapsed.TotalMilliseconds / samples;
                InterCommandDelayMs = (int)Math.Ceiling(averageMs) + 1;
                return InterCommandDelayMs;
            }
            catch
            {
                InterCommandDelayMs = previous;       // Read() already wrapped the error
                throw;
            }
        }

        // Three private aliases keep every method body razor-thin.
        // Get<T> is the one place reply-parse failures become FT891Exceptions:
        // Read is awaited OUTSIDE the try so engine-level FT891Exceptions and
        // OperationCanceledExceptions pass through untouched, never re-wrapped.
        private Task         Set(string cmd, CancellationToken ct)  => _engine.TransceiveAsync(cmd, 0, ct);
        private Task<string> Read(string cmd, CancellationToken ct) => _engine.TransceiveAsync(cmd, -1, ct);
        private async Task<T> Get<T>(string cmd, Func<string, T> parse, CancellationToken ct)
        {
            string raw = await Read(cmd, ct).ConfigureAwait(false);
            try { return parse(raw); }
            catch (Exception ex) { throw FT891Exception.Malformed(cmd, raw, ex); }
        }

        // VFO / Frequency
        /// <inheritdoc/>
        public Task<long> GetVfoAFrequencyAsync(CancellationToken cancellationToken = default)
            => Get("FA;", r => long.Parse(r.Substring(2, 9)), cancellationToken);
        /// <inheritdoc/>
        public Task SetVfoAFrequencyAsync(long hz, CancellationToken cancellationToken = default)
            => Set($"FA{hz:D9};", cancellationToken);
        /// <inheritdoc/>
        public Task<long> GetVfoBFrequencyAsync(CancellationToken cancellationToken = default)
            => Get("FB;", r => long.Parse(r.Substring(2, 9)), cancellationToken);
        /// <inheritdoc/>
        public Task SetVfoBFrequencyAsync(long hz, CancellationToken cancellationToken = default)
            => Set($"FB{hz:D9};", cancellationToken);
        /// <inheritdoc/>
        public Task CopyVfoAToVfoBAsync(CancellationToken cancellationToken = default)
            => Set("AB;", cancellationToken);
        /// <inheritdoc/>
        public Task CopyVfoBToVfoAAsync(CancellationToken cancellationToken = default)
            => Set("BA;", cancellationToken);
        /// <inheritdoc/>
        public Task SwapVfosAsync(CancellationToken cancellationToken = default)
            => Set("SV;", cancellationToken);
        /// <inheritdoc/>
        public Task BandUpAsync(CancellationToken cancellationToken = default)
            => Set("BU;", cancellationToken);
        /// <inheritdoc/>
        public Task BandDownAsync(CancellationToken cancellationToken = default)
            => Set("BD;", cancellationToken);
        /// <inheritdoc/>
        public Task FrequencyUpAsync(CancellationToken cancellationToken = default)
            => Set("UP;", cancellationToken);
        /// <inheritdoc/>
        public Task FrequencyDownAsync(CancellationToken cancellationToken = default)
            => Set("DN;", cancellationToken);
        /// <inheritdoc/>
        public Task ZeroInAsync(CancellationToken cancellationToken = default)
            => Set("ZI;", cancellationToken);
        /// <inheritdoc/>
        public Task SelectBandAsync(BandSelect band, CancellationToken cancellationToken = default)
            => Set($"BS{(int)band:D2};", cancellationToken);

        // Mode
        /// <inheritdoc/>
        public Task<OperatingMode> GetModeAsync(CancellationToken cancellationToken = default)
            => Get("MD0;", r => (OperatingMode)Convert.ToInt32(r.Substring(3, 1), 16), cancellationToken);
        /// <inheritdoc/>
        public Task SetModeAsync(OperatingMode mode, CancellationToken cancellationToken = default)
            => Set($"MD0{(int)mode:X1};", cancellationToken);

        // Memory
        /// <inheritdoc/>
        public Task<int> GetMemoryChannelAsync(CancellationToken cancellationToken = default)
            => Get("MC;", r => int.Parse(r.Substring(2, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetMemoryChannelAsync(int channel, CancellationToken cancellationToken = default)
            => Set($"MC{channel:D3};", cancellationToken);
        /// <inheritdoc/>
        public Task CopyVfoAToMemoryAsync(CancellationToken cancellationToken = default)
            => Set("AM;", cancellationToken);
        /// <inheritdoc/>
        public Task CopyMemoryToVfoAAsync(CancellationToken cancellationToken = default)
            => Set("MA;", cancellationToken);
        /// <inheritdoc/>
        public Task ChannelUpDownAsync(bool up, CancellationToken cancellationToken = default)
            => Set($"CH{(up ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task StoreToQuickMemoryBankAsync(CancellationToken cancellationToken = default)
            => Set("QI;", cancellationToken);
        /// <inheritdoc/>
        public Task RecallQuickMemoryBankAsync(CancellationToken cancellationToken = default)
            => Set("QR;", cancellationToken);
        /// <inheritdoc/>
        public Task WriteMemoryAsync(int ch, long hz, OperatingMode mode, string tag = "",
                                     CancellationToken cancellationToken = default)
        {
            // Payload mirrors the MR answer grid: ch(3) freq(9) clarifier
            // (+0000) RIT(0) XIT(0) mode VFO(0) tone-mode(0) tone(00) shift(0).
            string body = $"{ch:D3}{hz:D9}+000000{(int)mode:X1}0000";
            return string.IsNullOrEmpty(tag)
               ? Set($"MW{body}0;", cancellationToken)
               : Set($"MT{body}01{tag.PadRight(12).Substring(0, 12)};", cancellationToken);
        }
        /// <inheritdoc/>
        public Task<RadioInfo> ReadMemoryAsync(int channel, CancellationToken cancellationToken = default)
            => Get($"MR{channel:D3};", r => new RadioInfo(long.Parse(r.Substring(5, 9)),
                                                          (OperatingMode)Convert.ToInt32(r.Substring(21, 1), 16),
                                                          false, 0, false, int.Parse(r.Substring(2, 3))), cancellationToken);

        // TX / PTT
        /// <inheritdoc/>
        public Task<bool> IsTransmittingAsync(CancellationToken cancellationToken = default)
            => Get("TX;", r => r[2] != '0', cancellationToken);   // 1 = CAT TX, 2 = PTT/keyer TX
        /// <inheritdoc/>
        public Task SetMoxAsync(bool active, CancellationToken cancellationToken = default)
            => Set($"MX{(active ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetSplitAsync(CancellationToken cancellationToken = default)
            => Get("ST;", r => r[2] != '0', cancellationToken);   // 1 = split, 2 = split +5 kHz
        /// <inheritdoc/>
        public Task SetSplitAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"ST{(on ? 1 : 0)};", cancellationToken);

        // Power
        /// <inheritdoc/>
        public Task<bool> GetPowerAsync(CancellationToken cancellationToken = default)
            => Get("PS;", r => r[2] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetPowerAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"PS{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetTxPowerAsync(CancellationToken cancellationToken = default)
            => Get("PC;", r => int.Parse(r.Substring(2, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetTxPowerAsync(int watts, CancellationToken cancellationToken = default)
            => Set($"PC{FT891Ranges.TxPowerWatts.Clamp(watts):D3};", cancellationToken);

        // Audio
        /// <inheritdoc/>
        public Task<int> GetAfGainAsync(CancellationToken cancellationToken = default)
            => Get("AG0;", r => int.Parse(r.Substring(3, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetAfGainAsync(int level, CancellationToken cancellationToken = default)
            => Set($"AG0{FT891Ranges.AfGain.Clamp(level):D3};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetRfGainAsync(CancellationToken cancellationToken = default)
            => Get("RG0;", r => int.Parse(r.Substring(3, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetRfGainAsync(int level, CancellationToken cancellationToken = default)
            => Set($"RG0{FT891Ranges.RfGain.Clamp(level):D3};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetMicGainAsync(CancellationToken cancellationToken = default)
            => Get("MG;", r => int.Parse(r.Substring(2, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetMicGainAsync(int level, CancellationToken cancellationToken = default)
            => Set($"MG{FT891Ranges.MicGain.Clamp(level):D3};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetMonitorLevelAsync(CancellationToken cancellationToken = default)
            => Get("ML1;", r => int.Parse(r.Substring(3, 3)), cancellationToken);   // ML P1=1 selects the level
        /// <inheritdoc/>
        public Task SetMonitorLevelAsync(int level, CancellationToken cancellationToken = default)
            => Set($"ML1{FT891Ranges.MonitorLevel.Clamp(level):D3};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetSqlLevelAsync(CancellationToken cancellationToken = default)
            => Get("SQ0;", r => int.Parse(r.Substring(3, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetSqlLevelAsync(int level, CancellationToken cancellationToken = default)
            => Set($"SQ0{FT891Ranges.SquelchLevel.Clamp(level):D3};", cancellationToken);

        // RF / Antenna
        /// <inheritdoc/>
        public Task<bool> GetRfAttenuatorAsync(CancellationToken cancellationToken = default)
            => Get("RA0;", r => r[3] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetRfAttenuatorAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"RA0{(on ? 1 : 0)};", cancellationToken);     // single fixed ~12 dB stage
        /// <inheritdoc/>
        public Task<bool> GetPreampAsync(CancellationToken cancellationToken = default)
            => Get("PA0;", r => r[3] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetPreampAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"PA0{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<TunerState> GetTunerStateAsync(CancellationToken cancellationToken = default)
            => Get("AC;", r => (TunerState)int.Parse(r.Substring(4, 1)), cancellationToken);
        /// <inheritdoc/>
        public Task SetTunerStateAsync(TunerState state, CancellationToken cancellationToken = default)
            => Set($"AC00{(int)state};", cancellationToken);

        // DSP / Filters
        /// <inheritdoc/>
        public Task<AgcMode> GetAgcModeAsync(CancellationToken cancellationToken = default)
            => Get("GT0;", r => (AgcMode)int.Parse(r.Substring(3, 1)), cancellationToken);
        /// <inheritdoc/>
        public Task SetAgcModeAsync(AgcMode mode, CancellationToken cancellationToken = default)
            => Set($"GT0{(int)mode};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetNoiseReductionAsync(CancellationToken cancellationToken = default)
            => Get("NR0;", r => r[3] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetNoiseReductionAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"NR0{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetNoiseReductionLevelAsync(CancellationToken cancellationToken = default)
            => Get("RL0;", r => int.Parse(r.Substring(3, 2)), cancellationToken);
        /// <inheritdoc/>
        public Task SetNoiseReductionLevelAsync(int level, CancellationToken cancellationToken = default)
            => Set($"RL0{FT891Ranges.NoiseReductionLevel.Clamp(level):D2};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetNoiseBlankerAsync(CancellationToken cancellationToken = default)
            => Get("NB0;", r => r[3] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetNoiseBlankerAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"NB0{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetNoiseBlankerLevelAsync(CancellationToken cancellationToken = default)
            => Get("NL0;", r => int.Parse(r.Substring(3, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetNoiseBlankerLevelAsync(int level, CancellationToken cancellationToken = default)
            => Set($"NL0{FT891Ranges.NoiseBlankerLevel.Clamp(level):D3};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetAutoNotchAsync(CancellationToken cancellationToken = default)
            => Get("BC0;", r => r[3] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetAutoNotchAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"BC0{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public async Task<(bool On, int Frequency)> GetManualNotchAsync(CancellationToken cancellationToken = default)
        {
            // BP P2 selects: 0 = on/off, 1 = frequency  -  one round-trip each.
            bool on   = await Get("BP00;", r => r.Substring(4, 3) != "000", cancellationToken).ConfigureAwait(false);
            int  freq = await Get("BP01;", r => int.Parse(r.Substring(4, 3)), cancellationToken).ConfigureAwait(false);
            return (on, freq);
        }
        /// <inheritdoc/>
        public async Task SetManualNotchAsync(bool on, int frequency, CancellationToken cancellationToken = default)
        {
            await Set($"BP00{(on ? "001" : "000")};", cancellationToken).ConfigureAwait(false);
            await Set($"BP01{FT891Ranges.ManualNotchFrequency.Clamp(frequency):D3};", cancellationToken).ConfigureAwait(false);
        }
        /// <inheritdoc/>
        public Task<(bool On, int Shift)> GetIfShiftAsync(CancellationToken cancellationToken = default)
            => Get("IS0;", r => (r[3] == '1', (r[4] == '-' ? -1 : 1) * int.Parse(r.Substring(5, 4))), cancellationToken);
        /// <inheritdoc/>
        public Task SetIfShiftAsync(bool on, int shiftHz, CancellationToken cancellationToken = default)
            => Set($"IS0{(on ? 1 : 0)}{(shiftHz >= 0 ? "+" : "-")}{Math.Abs(shiftHz):D4};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetBandwidthAsync(CancellationToken cancellationToken = default)
            => Get("SH0;", r => int.Parse(r.Substring(4, r.Length - 5)), cancellationToken);   // skip "SH0" + on flag
        /// <inheritdoc/>
        public Task SetBandwidthAsync(int index, CancellationToken cancellationToken = default)
            => Set($"SH01{index:D2};", cancellationToken);        // the '1' turns the width selection on
        /// <inheritdoc/>
        public async Task<(bool On, int Frequency)> GetContourAsync(CancellationToken cancellationToken = default)
        {
            // CO P2 selects: 00 = on/off, 01 = frequency  -  one round-trip each.
            bool on   = await Get("CO00;", r => r.Substring(4, 4) != "0000", cancellationToken).ConfigureAwait(false);
            int  freq = await Get("CO01;", r => int.Parse(r.Substring(4, 4)), cancellationToken).ConfigureAwait(false);
            return (on, freq);
        }
        /// <inheritdoc/>
        public async Task SetContourAsync(bool on, int frequencyHz, CancellationToken cancellationToken = default)
        {
            await Set($"CO00{(on ? "0001" : "0000")};", cancellationToken).ConfigureAwait(false);
            await Set($"CO01{FT891Ranges.ContourFrequencyHz.Clamp(frequencyHz):D4};", cancellationToken).ConfigureAwait(false);
        }

        // CW
        /// <inheritdoc/>
        public Task<int> GetKeySpeedAsync(CancellationToken cancellationToken = default)
            => Get("KS;", r => int.Parse(r.Substring(2, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetKeySpeedAsync(int wpm, CancellationToken cancellationToken = default)
            => Set($"KS{FT891Ranges.KeySpeedWpm.Clamp(wpm):D3};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetKeyPitchAsync(CancellationToken cancellationToken = default)
            => Get("KP;", r => int.Parse(r.Substring(2, 2)), cancellationToken);
        /// <inheritdoc/>
        public Task SetKeyPitchAsync(int index, CancellationToken cancellationToken = default)
            => Set($"KP{index:D2};", cancellationToken);
        /// <inheritdoc/>
        public Task<BreakInMode> GetBreakInModeAsync(CancellationToken cancellationToken = default)
            => Get("BI;", r => (BreakInMode)int.Parse(r.Substring(2, 1)), cancellationToken);
        /// <inheritdoc/>
        public Task SetBreakInModeAsync(BreakInMode mode, CancellationToken cancellationToken = default)
            => Set($"BI{(int)mode};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetSemiBreakInDelayAsync(CancellationToken cancellationToken = default)
            => Get("SD;", r => int.Parse(r.Substring(2, 4)), cancellationToken);
        /// <inheritdoc/>
        public Task SetSemiBreakInDelayAsync(int ms, CancellationToken cancellationToken = default)
            => Set($"SD{FT891Ranges.SemiBreakInDelayMs.Clamp(ms):D4};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetCwSpotAsync(CancellationToken cancellationToken = default)
            => Get("CS;", r => r[2] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetCwSpotAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"CS{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetKeyerAsync(CancellationToken cancellationToken = default)
            => Get("KR;", r => r[2] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetKeyerAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"KR{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public async Task SendCwAsync(string text, CancellationToken cancellationToken = default)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            // The FT-891 has no free-text keying command: text is loaded into
            // keyer memory 1 (clobbering it) and played back with KY6  -  the
            // same mechanism Hamlib uses. 50 chars per memory load.
            text = text.ToUpper();
            for (int i = 0; i < text.Length; i += 50)
            {
                await SetKeyerMemoryAsync(1, text.Substring(i, Math.Min(50, text.Length - i)), cancellationToken);
                await PlayKeyerMemoryAsync(1, cancellationToken);
            }
        }
        /// <inheritdoc/>
        public Task PlayKeyerMemoryAsync(int slot, CancellationToken cancellationToken = default)
            // KY P1: '6'-'9' play keyer memories 1-4, 'A' plays memory 5.
            => Set($"KY{"6789A"[FT891Ranges.KeyerMemorySlot.Clamp(slot) - 1]};", cancellationToken);
        /// <inheritdoc/>
        public Task<string> GetKeyerMemoryAsync(int slot, CancellationToken cancellationToken = default)
            => Get($"KM{FT891Ranges.KeyerMemorySlot.Clamp(slot)};", r => r.Substring(3, r.Length - 4).Trim(), cancellationToken);
        /// <inheritdoc/>
        public Task SetKeyerMemoryAsync(int slot, string msg, CancellationToken cancellationToken = default)
            => msg == null
               ? throw new ArgumentNullException(nameof(msg))
               : Set($"KM{FT891Ranges.KeyerMemorySlot.Clamp(slot)}{(msg.Length > 50 ? msg.Substring(0, 50) : msg)};", cancellationToken);

        // VOX
        /// <inheritdoc/>
        public Task<bool> GetVoxAsync(CancellationToken cancellationToken = default)
            => Get("VX;", r => r[2] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetVoxAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"VX{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetVoxGainAsync(CancellationToken cancellationToken = default)
            => Get("VG;", r => int.Parse(r.Substring(2, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetVoxGainAsync(int level, CancellationToken cancellationToken = default)
            => Set($"VG{FT891Ranges.VoxGain.Clamp(level):D3};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetVoxDelayAsync(CancellationToken cancellationToken = default)
            => Get("VD;", r => int.Parse(r.Substring(2, 4)), cancellationToken);
        /// <inheritdoc/>
        public Task SetVoxDelayAsync(int ms, CancellationToken cancellationToken = default)
            => Set($"VD{FT891Ranges.VoxDelayMs.Clamp(ms):D4};", cancellationToken);

        // Speech processor
        /// <inheritdoc/>
        public Task<bool> GetSpeechProcessorAsync(CancellationToken cancellationToken = default)
            => Get("PR0;", r => r[3] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetSpeechProcessorAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"PR0{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetSpeechProcessorLevelAsync(CancellationToken cancellationToken = default)
            => Get("PL;", r => int.Parse(r.Substring(2, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetSpeechProcessorLevelAsync(int level, CancellationToken cancellationToken = default)
            => Set($"PL{FT891Ranges.SpeechProcessorLevel.Clamp(level):D3};", cancellationToken);

        // Clarifier  -  the FT-891 has no CF command. State lives in the IF
        // frame (sign @14, offset @15-18, RX-clar flag @19); on/off is set
        // with RT, and the offset with RC (clear) + RU/RD (step up/down by
        // an absolute amount).
        /// <inheritdoc/>
        public Task<(bool On, int OffsetHz)> GetClarifierAsync(CancellationToken cancellationToken = default)
            => Get("IF;", r => (r[19] == '1', (r[14] == '-' ? -1 : 1) * int.Parse(r.Substring(15, 4))), cancellationToken);
        /// <inheritdoc/>
        public async Task SetClarifierAsync(bool on, int offsetHz, CancellationToken cancellationToken = default)
        {
            await Set($"RT{(on ? 1 : 0)};", cancellationToken).ConfigureAwait(false);
            await Set("RC;", cancellationToken).ConfigureAwait(false);
            if (offsetHz > 0)      await Set($"RU{Math.Min(offsetHz, 9999):D4};", cancellationToken).ConfigureAwait(false);
            else if (offsetHz < 0) await Set($"RD{Math.Min(-offsetHz, 9999):D4};", cancellationToken).ConfigureAwait(false);
        }
        /// <inheritdoc/>
        public Task ClarifierUpAsync(int steps, CancellationToken cancellationToken = default)
            => Set($"RU{steps:D4};", cancellationToken);
        /// <inheritdoc/>
        public Task ClarifierDownAsync(int steps, CancellationToken cancellationToken = default)
            => Set($"RD{steps:D4};", cancellationToken);
        /// <inheritdoc/>
        public Task ClarifierClearAsync(CancellationToken cancellationToken = default)
            => Set("RC;", cancellationToken);

        // CTCSS
        /// <inheritdoc/>
        public Task<bool> GetCtcssAsync(CancellationToken cancellationToken = default)
            => Get("CT0;", r => r[3] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetCtcssAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"CT0{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<int> GetCtcssDcsNumberAsync(CancellationToken cancellationToken = default)
            => Get("CN00;", r => int.Parse(r.Substring(4, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task SetCtcssDcsNumberAsync(int n, CancellationToken cancellationToken = default)
            => Set($"CN00{FT891Ranges.CtcssDcsNumber.Clamp(n):D3};", cancellationToken);
        /// <inheritdoc/>
        public Task<RepeaterShift> GetRepeaterShiftAsync(CancellationToken cancellationToken = default)
            => Get("OS0;", r => (RepeaterShift)int.Parse(r.Substring(3, 1)), cancellationToken);
        /// <inheritdoc/>
        public Task SetRepeaterShiftAsync(RepeaterShift shift, CancellationToken cancellationToken = default)
            => Set($"OS0{(int)shift};", cancellationToken);

        // Scan
        /// <inheritdoc/>
        public Task<ScanMode> GetScanModeAsync(CancellationToken cancellationToken = default)
            => Get("SC;", r => (ScanMode)int.Parse(r.Substring(2, 1)), cancellationToken);
        /// <inheritdoc/>
        public Task SetScanModeAsync(ScanMode mode, CancellationToken cancellationToken = default)
            => Set($"SC{(int)mode};", cancellationToken);

        // Meters / Status
        /// <inheritdoc/>
        public Task<int> GetSMeterAsync(CancellationToken cancellationToken = default)
            => Get("SM0;", r => int.Parse(r.Substring(3, 3)), cancellationToken);
        /// <inheritdoc/>
        public Task<MeterReading> ReadMeterAsync(MeterType type, CancellationToken cancellationToken = default)
            => Get($"RM{(int)type};", r => new MeterReading(type, int.Parse(r.Substring(3, 3))), cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetBusyAsync(CancellationToken cancellationToken = default)
            => Get("BY;", r => r[2] == '1', cancellationToken);
        /// <inheritdoc/>
        public async Task<RadioInfo> GetRadioInfoAsync(CancellationToken cancellationToken = default)
        {
            // The IF frame carries channel/frequency/clarifier/mode  -  but no
            // TX or split flags (IF P10 is the repeater shift). Those need
            // their own one-byte reads: TX; and ST;.
            var info = await Get("IF;", r => new RadioInfo(
                   FrequencyHz:   long.Parse(r.Substring(5, 9)),
                   Mode:          (OperatingMode)Convert.ToInt32(r.Substring(21, 1), 16),
                   IsTransmitting: false,
                   SMeter:        0,
                   SplitActive:   false,
                   MemoryChannel: int.Parse(r.Substring(2, 3))), cancellationToken).ConfigureAwait(false);
            bool tx    = await IsTransmittingAsync(cancellationToken).ConfigureAwait(false);
            bool split = await GetSplitAsync(cancellationToken).ConfigureAwait(false);
            return info with { IsTransmitting = tx, SplitActive = split };
        }
        /// <inheritdoc/>
        public Task<string> GetRadioIdAsync(CancellationToken cancellationToken = default)
            => Get("ID;", r => r.Substring(2).TrimEnd(';'), cancellationToken);
        /// <inheritdoc/>
        public Task<RadioInfo> GetOppositeVfoInfoAsync(CancellationToken cancellationToken = default)
            => Get("OI;", r => new RadioInfo(long.Parse(r.Substring(5, 9)),
                                             (OperatingMode)Convert.ToInt32(r.Substring(21, 1), 16),
                                             false, 0, false, int.Parse(r.Substring(2, 3))), cancellationToken);

        // Display / UI
        /// <inheritdoc/>
        public Task<DimmerSettings> GetDimmerAsync(CancellationToken cancellationToken = default)
            => Get("DA;", r => new DimmerSettings(int.Parse(r.Substring(2, 2)),
                                                  int.Parse(r.Substring(4, 2)),
                                                  int.Parse(r.Substring(6, 2)),
                                                  int.Parse(r.Substring(8, 2))), cancellationToken);
        /// <inheritdoc/>
        public Task SetDimmerAsync(DimmerSettings settings, CancellationToken cancellationToken = default)
            => settings == null
               ? throw new ArgumentNullException(nameof(settings))
               : Set($"DA{FT891Ranges.LcdContrast.Clamp(settings.LcdContrast):D2}" +
                     $"{FT891Ranges.BacklightLevel.Clamp(settings.BacklightLevel):D2}" +
                     $"{FT891Ranges.DimmerLevel.Clamp(settings.LcdLevel):D2}" +
                     $"{FT891Ranges.TxBusyLevel.Clamp(settings.TxBusyLevel):D2};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetLockAsync(CancellationToken cancellationToken = default)
            => Get("LK;", r => r[2] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetLockAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"LK{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetFastStepAsync(CancellationToken cancellationToken = default)
            => Get("FS;", r => r[2] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetFastStepAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"FS{(on ? 1 : 0)};", cancellationToken);
        /// <inheritdoc/>
        public Task<bool> GetAutoInformationAsync(CancellationToken cancellationToken = default)
            => Get("AI;", r => r[2] == '1', cancellationToken);
        /// <inheritdoc/>
        public Task SetAutoInformationAsync(bool on, CancellationToken cancellationToken = default)
            => Set($"AI{(on ? 1 : 0)};", cancellationToken);

        // Playback
        /// <inheritdoc/>
        public Task PlaybackAsync(int slot, CancellationToken cancellationToken = default)
            => Set($"PB0{FT891Ranges.VoiceMemorySlot.Clamp(slot)};", cancellationToken);
        /// <inheritdoc/>
        public Task LoadMessageAsync(int slot, CancellationToken cancellationToken = default)
            => Set($"LM0{FT891Ranges.VoiceMemorySlot.Clamp(slot)};", cancellationToken);

        // Raw
        /// <inheritdoc/>
        public Task<string> SendRawCommandAsync(string command, int expectedBytes = -1,
                                                CancellationToken cancellationToken = default)
            => command == null
               ? throw new ArgumentNullException(nameof(command))
               : _engine.TransceiveAsync(command, expectedBytes, cancellationToken);
    }
}
