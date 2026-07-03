using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Interface
    // -----------------------------------------------------------------

    /// <summary>
    /// The full async command surface of the Yaesu FT-891 CAT protocol.
    /// Each method maps to one CAT command (shown in its summary, e.g.
    /// <c>FA;</c>). The standard implementation is <see cref="FT891Cat"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Unless noted otherwise, every method that talks to the radio throws
    /// <see cref="FT891Exception"/> on any runtime failure  -  connection not
    /// open, radio not responding, transport fault, or unparseable reply  - 
    /// with the original error preserved as the inner exception. Numeric
    /// setter arguments are clamped to the radio's legal range rather than
    /// rejected.
    /// </para>
    /// <para>
    /// Methods that take a <c>cancellationToken</c> throw
    /// <see cref="OperationCanceledException"/> (not <see cref="FT891Exception"/>)
    /// when cancellation is requested. Because each underlying read blocks for
    /// up to the transport timeout, cancellation can take up to one timeout to
    /// take effect.
    /// </para>
    /// </remarks>
    public interface ICatInterface : IDisposable
    {
        /// <summary>
        /// Opens the connection to the radio. Safe to call when already open.
        /// </summary>
        /// <exception cref="FT891Exception">The port or socket could not be opened.</exception>
        void Connect();

        /// <summary>
        /// Closes the connection to the radio. Never throws; safe to call
        /// when already closed.
        /// </summary>
        void Disconnect();

        /// <summary>True while the connection to the radio is open.</summary>
        bool IsConnected { get; }

        /// <summary>
        /// Minimum gap, in milliseconds, enforced between consecutive CAT
        /// commands  -  the radio is slower than the library, and command
        /// bursts (e.g. polling loops) can outrun it. Default 10; 0 disables.
        /// </summary>
        int InterCommandDelayMs { get; set; }

        /// <summary>
        /// Number of extra attempts to make when a command times out before
        /// giving up. 0 (the default) means a single attempt. Only timeouts
        /// retry  -  parse failures, not-connected, and transport faults fail
        /// immediately. Negative values clamp to 0.
        /// </summary>
        int TimeoutRetryCount { get; set; }

        /// <summary>
        /// The last CAT command actually written to the wire (with its
        /// trailing <c>';'</c>), or null before any command has been sent.
        /// </summary>
        string LastCommand { get; }

        /// <summary>
        /// The raw reply text of the last <b>completed</b> command  -  the exact
        /// frame taken off the wire. <see cref="string.Empty"/> after a
        /// set-only command (which produces no reply); null before any command
        /// has completed. A failed command leaves the previous value intact  - 
        /// except a parse failure, where the reply itself was read
        /// successfully and IS captured here, letting you inspect exactly what
        /// the radio said.
        /// </summary>
        string LastResponse { get; }

        /// <summary>
        /// A copy of the exact bytes taken off the wire by the last completed
        /// command  -  empty after a set-only command, null before any command
        /// has completed. Each call returns a fresh copy.
        /// </summary>
        /// <returns>The raw response bytes, or null.</returns>
        byte[] LastResponseBytes();

        /// <summary>
        /// Raised with each frame as it is sent to the radio (once per
        /// attempt, so <see cref="TimeoutRetryCount"/> retries raise it
        /// again). Keep handlers fast  -  they run inside the command lock;
        /// exceptions they throw are ignored.
        /// </summary>
        event Action<string> FrameSent;

        /// <summary>
        /// Raised with each raw reply as it is taken off the wire (completed
        /// reads only  -  never for set-only commands or timed-out attempts).
        /// Keep handlers fast  -  they run inside the command lock; exceptions
        /// they throw are ignored.
        /// </summary>
        event Action<string> FrameReceived;

        /// <summary>
        /// Connects (if needed) and calibrates <see cref="InterCommandDelayMs"/>
        /// against the radio actually on the other end of the wire, instead of
        /// the one-size-fits-all 10 ms default: fires <paramref name="samples"/>
        /// timed <c>ID;</c> round-trips with pacing disabled, then sets the
        /// delay to the average round-trip, rounded up, plus 1 ms for smooth
        /// operation. If calibration fails the previous delay is restored.
        /// </summary>
        /// <param name="samples">Number of timed round-trips to average; minimum 1.</param>
        /// <param name="cancellationToken">Cancels the calibration; the previous delay is restored.</param>
        /// <returns>The delay, in milliseconds, the calibration settled on.</returns>
        /// <exception cref="FT891Exception">The connection could not be opened or the radio did not respond.</exception>
        Task<int> InitializeLibraryAsync(int samples = 10, CancellationToken cancellationToken = default);

        /// <summary>
        /// Runs every read command in the interface against the radio, in
        /// sequence, and reports one <c>(Function, Result)</c> entry each  - 
        /// <c>"PASS"</c>, or <c>"FAIL  -  ExceptionType: message"</c>  -  so the
        /// list can be iterated to show exactly which calls aren't working.
        /// Read-only on purpose: a diagnostic must never key the transmitter
        /// or change the radio's state. (<see cref="ReadMemoryAsync"/> is
        /// excluded  -  it fails legitimately on an unprogrammed channel, which
        /// would read as a false alarm.) Command failures are reported in the
        /// list, never raised; cancellation is the exception  -  it stops the
        /// run and propagates, discarding the partial report.
        /// </summary>
        /// <param name="cancellationToken">Stops the diagnostic run; the partial report is discarded.</param>
        /// <returns>One <c>(Function, Result)</c> entry per read command.</returns>
        Task<List<(string Function, string Result)>> RunDiagnosticAsync(CancellationToken cancellationToken = default);

        // ---------------- VFO / Frequency ----------------

        /// <summary>Reads the VFO-A frequency in Hz (<c>FA;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Frequency in Hz, e.g. 14074000.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<long>          GetVfoAFrequencyAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the VFO-A frequency (<c>FA...;</c>).</summary>
        /// <param name="hz">Frequency in Hz, e.g. 14074000.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetVfoAFrequencyAsync(long hz, CancellationToken cancellationToken = default);
        /// <summary>Reads the VFO-B frequency in Hz (<c>FB;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Frequency in Hz.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<long>          GetVfoBFrequencyAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the VFO-B frequency (<c>FB...;</c>).</summary>
        /// <param name="hz">Frequency in Hz.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetVfoBFrequencyAsync(long hz, CancellationToken cancellationToken = default);
        /// <summary>Copies VFO-A to VFO-B (<c>AB;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                CopyVfoAToVfoBAsync(CancellationToken cancellationToken = default);
        /// <summary>Copies VFO-B to VFO-A (<c>BA;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                CopyVfoBToVfoAAsync(CancellationToken cancellationToken = default);
        /// <summary>Swaps VFO-A and VFO-B (<c>SV;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SwapVfosAsync(CancellationToken cancellationToken = default);
        /// <summary>Steps up to the next ham band (<c>BU;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                BandUpAsync(CancellationToken cancellationToken = default);
        /// <summary>Steps down to the previous ham band (<c>BD;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                BandDownAsync(CancellationToken cancellationToken = default);
        /// <summary>Jumps directly to a ham band (<c>BS...;</c>).</summary>
        /// <param name="band">The band to select.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SelectBandAsync(BandSelect band, CancellationToken cancellationToken = default);
        /// <summary>Nudges the frequency up one step, like turning the dial (<c>UP;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                FrequencyUpAsync(CancellationToken cancellationToken = default);
        /// <summary>Nudges the frequency down one step, like turning the dial (<c>DN;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                FrequencyDownAsync(CancellationToken cancellationToken = default);
        /// <summary>Auto-zero-beats a CW signal so it lands on the key pitch (<c>ZI;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                ZeroInAsync(CancellationToken cancellationToken = default);

        // ---------------- Mode ----------------

        /// <summary>Reads the operating mode (<c>MD0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The current <see cref="OperatingMode"/>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<OperatingMode> GetModeAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the operating mode (<c>MD0...;</c>).</summary>
        /// <param name="mode">The mode to select.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetModeAsync(OperatingMode mode, CancellationToken cancellationToken = default);

        // ---------------- Memory ----------------

        /// <summary>Reads the current memory channel number (<c>MC;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The channel number.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetMemoryChannelAsync(CancellationToken cancellationToken = default);
        /// <summary>Selects a memory channel (<c>MC...;</c>).</summary>
        /// <param name="channel">The channel number to select.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetMemoryChannelAsync(int channel, CancellationToken cancellationToken = default);
        /// <summary>Copies VFO-A into the current memory channel (<c>AM;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                CopyVfoAToMemoryAsync(CancellationToken cancellationToken = default);
        /// <summary>Copies the current memory channel into VFO-A (<c>MA;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                CopyMemoryToVfoAAsync(CancellationToken cancellationToken = default);
        /// <summary>Steps the memory channel up or down (<c>CH...;</c>).</summary>
        /// <param name="up"><see langword="true"/> for up, <see langword="false"/> for down.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                ChannelUpDownAsync(bool up, CancellationToken cancellationToken = default);
        /// <summary>
        /// Programs a memory channel with a frequency, mode and optional
        /// 8-character tag (<c>MW...;</c> untagged, <c>MT...;</c> tagged).
        /// </summary>
        /// <param name="ch">Channel number to write.</param>
        /// <param name="hz">Frequency in Hz.</param>
        /// <param name="mode">Operating mode to store.</param>
        /// <param name="tag">Optional channel label; padded/truncated to 12 characters.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                WriteMemoryAsync(int ch, long hz, OperatingMode mode, string tag = "",
                                             CancellationToken cancellationToken = default);
        /// <summary>Reads a memory channel's frequency and mode (<c>MR...;</c>).
        /// Fails on an unprogrammed channel.</summary>
        /// <param name="channel">Channel number to read.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>A <see cref="RadioInfo"/> with the channel's frequency and mode.</returns>
        /// <exception cref="FT891Exception">The radio could not be read, or the channel is unprogrammed.</exception>
        Task<RadioInfo>     ReadMemoryAsync(int channel, CancellationToken cancellationToken = default);
        /// <summary>Stores the current VFO into the quick memory bank (<c>QI;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                StoreToQuickMemoryBankAsync(CancellationToken cancellationToken = default);
        /// <summary>Recalls the quick memory bank (<c>QR;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                RecallQuickMemoryBankAsync(CancellationToken cancellationToken = default);

        // ---------------- TX / PTT ----------------

        /// <summary>Reports whether the radio is currently transmitting (<c>TX;</c>  -  covers CAT, PTT and keyer TX).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> while transmitting.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          IsTransmittingAsync(CancellationToken cancellationToken = default);
        /// <summary>Keys or unkeys the transmitter via MOX (<c>MX...;</c>). Use with care.</summary>
        /// <param name="active"><see langword="true"/> to transmit, <see langword="false"/> to receive.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetMoxAsync(bool active, CancellationToken cancellationToken = default);
        /// <summary>Reads whether split operation (TX on VFO-B) is active (<c>ST;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when split is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetSplitAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns split operation on or off (<c>ST...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable split.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetSplitAsync(bool on, CancellationToken cancellationToken = default);

        // ---------------- Power ----------------

        /// <summary>Reads whether the radio is powered on (<c>PS;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when powered on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetPowerAsync(CancellationToken cancellationToken = default);
        /// <summary>Powers the radio on or off (<c>PS...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to power on.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetPowerAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads the TX power setting in watts (<c>PC;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>TX power in watts.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetTxPowerAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the TX power (<c>PC...;</c>).</summary>
        /// <param name="watts">TX power in watts; clamped to 5-100.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetTxPowerAsync(int watts, CancellationToken cancellationToken = default);

        // ---------------- Audio ----------------

        /// <summary>Reads the AF (volume) gain (<c>AG0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Gain, 0-255.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetAfGainAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the AF (volume) gain (<c>AG0...;</c>).</summary>
        /// <param name="level">Gain; clamped to 0-255.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetAfGainAsync(int level, CancellationToken cancellationToken = default);
        /// <summary>Reads the RF gain (<c>RG0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Gain, 0-30.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetRfGainAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the RF gain (<c>RG0...;</c>).</summary>
        /// <param name="level">Gain; clamped to 0-30.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetRfGainAsync(int level, CancellationToken cancellationToken = default);
        /// <summary>Reads the microphone gain (<c>MG;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Gain, 0-100.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetMicGainAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the microphone gain (<c>MG...;</c>).</summary>
        /// <param name="level">Gain; clamped to 0-100.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetMicGainAsync(int level, CancellationToken cancellationToken = default);
        /// <summary>Reads the squelch level (<c>SQ0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Level, 0-100.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetSqlLevelAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the squelch level (<c>SQ0...;</c>).</summary>
        /// <param name="level">Level; clamped to 0-100.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetSqlLevelAsync(int level, CancellationToken cancellationToken = default);
        /// <summary>Reads the TX monitor level (<c>ML1;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Level, 0-100.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetMonitorLevelAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the TX monitor level (<c>ML1...;</c>).</summary>
        /// <param name="level">Level; clamped to 0-100.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetMonitorLevelAsync(int level, CancellationToken cancellationToken = default);

        // ---------------- RF / Antenna ----------------

        /// <summary>Reads whether the RF attenuator is engaged (<c>RA0;</c>).
        /// The FT-891 has a single fixed (~12 dB) attenuator stage.</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when the attenuator is in line.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetRfAttenuatorAsync(CancellationToken cancellationToken = default);
        /// <summary>Engages or bypasses the RF attenuator (<c>RA0...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to engage the attenuator.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetRfAttenuatorAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads whether the receive preamp (IPO off) is enabled (<c>PA0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when the preamp is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetPreampAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns the receive preamp on or off (<c>PA0...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable the preamp.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetPreampAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads the antenna tuner state (<c>AC;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The current <see cref="TunerState"/>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<TunerState>    GetTunerStateAsync(CancellationToken cancellationToken = default);
        /// <summary>Controls the antenna tuner: off, on, or start a tuning cycle (<c>AC00...;</c>).</summary>
        /// <param name="state">The desired tuner state; <see cref="TunerState.Start"/> begins tuning.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetTunerStateAsync(TunerState state, CancellationToken cancellationToken = default);

        // ---------------- DSP / Filters ----------------

        /// <summary>Reads the AGC mode (<c>GT0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The current <see cref="AgcMode"/>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<AgcMode>       GetAgcModeAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the AGC mode (<c>GT0...;</c>).</summary>
        /// <param name="mode">The AGC mode to select.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetAgcModeAsync(AgcMode mode, CancellationToken cancellationToken = default);
        /// <summary>Reads whether DSP noise reduction is enabled (<c>NR0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when noise reduction is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetNoiseReductionAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns DSP noise reduction on or off (<c>NR0...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetNoiseReductionAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads the noise reduction level (<c>RL0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Level, 1-15.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetNoiseReductionLevelAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the noise reduction level (<c>RL0...;</c>).</summary>
        /// <param name="level">Level; clamped to 1-15.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetNoiseReductionLevelAsync(int level, CancellationToken cancellationToken = default);
        /// <summary>Reads whether the noise blanker is enabled (<c>NB0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when the noise blanker is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetNoiseBlankerAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns the noise blanker on or off (<c>NB0...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetNoiseBlankerAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads the noise blanker level (<c>NL0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Level, 1-10.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetNoiseBlankerLevelAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the noise blanker level (<c>NL0...;</c>).</summary>
        /// <param name="level">Level; clamped to 1-10.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetNoiseBlankerLevelAsync(int level, CancellationToken cancellationToken = default);
        /// <summary>Reads whether the auto (DNF) notch filter is enabled (<c>BC0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when the auto notch is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetAutoNotchAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns the auto (DNF) notch filter on or off (<c>BC0...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetAutoNotchAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads the manual notch filter state and frequency
        /// (<c>BP00;</c> + <c>BP01;</c>  -  two round-trips).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><c>On</c> plus the notch <c>Frequency</c> setting (x10 Hz steps, 1-320).</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<(bool On, int Frequency)>       GetManualNotchAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the manual notch filter (<c>BP00...;</c> + <c>BP01...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="frequency">Notch frequency setting; clamped to 1-320 (x10 Hz steps).</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetManualNotchAsync(bool on, int frequency, CancellationToken cancellationToken = default);
        /// <summary>Reads the IF shift state and offset (<c>IS0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><c>On</c> plus the signed <c>Shift</c> in Hz.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<(bool On, int Shift)>           GetIfShiftAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the IF shift (<c>IS0...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="shiftHz">Signed shift in Hz.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetIfShiftAsync(bool on, int shiftHz, CancellationToken cancellationToken = default);
        /// <summary>Reads the IF bandwidth (width) selection index (<c>SH0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The bandwidth index (meaning depends on the current mode).</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetBandwidthAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the IF bandwidth (width) by selection index (<c>SH01...;</c>).</summary>
        /// <param name="index">The bandwidth index (meaning depends on the current mode).</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetBandwidthAsync(int index, CancellationToken cancellationToken = default);
        /// <summary>Reads the contour filter state and frequency
        /// (<c>CO00;</c> + <c>CO01;</c>  -  two round-trips).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><c>On</c> plus the contour <c>Frequency</c> in Hz (10-3200).</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<(bool On, int Frequency)> GetContourAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the contour filter (<c>CO00...;</c> + <c>CO01...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="frequencyHz">Contour frequency in Hz; clamped to 10-3200.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetContourAsync(bool on, int frequencyHz, CancellationToken cancellationToken = default);

        // ---------------- CW ----------------

        /// <summary>Reads the CW keyer speed (<c>KS;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Speed in words per minute.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetKeySpeedAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the CW keyer speed (<c>KS...;</c>).</summary>
        /// <param name="wpm">Speed in words per minute; clamped to 4-60.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetKeySpeedAsync(int wpm, CancellationToken cancellationToken = default);
        /// <summary>Reads the CW key (sidetone) pitch index (<c>KP;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The pitch index (each step = 10 Hz starting at 300 Hz).</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetKeyPitchAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the CW key (sidetone) pitch by index (<c>KP...;</c>).</summary>
        /// <param name="index">The pitch index (each step = 10 Hz starting at 300 Hz).</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetKeyPitchAsync(int index, CancellationToken cancellationToken = default);
        /// <summary>Reads the CW break-in mode (<c>BI;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The current <see cref="BreakInMode"/>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<BreakInMode>   GetBreakInModeAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the CW break-in mode (<c>BI...;</c>).</summary>
        /// <param name="mode">The break-in mode to select.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetBreakInModeAsync(BreakInMode mode, CancellationToken cancellationToken = default);
        /// <summary>Reads the semi break-in (TX->RX hang) delay (<c>SD;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Delay in milliseconds.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetSemiBreakInDelayAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the semi break-in (TX->RX hang) delay (<c>SD...;</c>).</summary>
        /// <param name="ms">Delay in milliseconds; clamped to 1-2500.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetSemiBreakInDelayAsync(int ms, CancellationToken cancellationToken = default);
        /// <summary>Reads whether the CW spot tone is enabled (<c>CS;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when the spot tone is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetCwSpotAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns the CW spot tone on or off (<c>CS...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetCwSpotAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads whether the internal electronic keyer is enabled (<c>KR;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when the keyer is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetKeyerAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns the internal electronic keyer on or off (<c>KR...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetKeyerAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>
        /// Sends text as CW. The FT-891 has no free-text keying command, so
        /// each 50-character chunk is loaded into <b>keyer memory 1</b>
        /// (overwriting it) and played back (<c>KM1...;</c> + <c>KY6;</c>).
        /// The radio transmits  -  make sure that is what you want.
        /// </summary>
        /// <param name="text">The text to send; converted to upper case. Must not be null.</param>
        /// <param name="cancellationToken">Cancels between chunks; already-keyed text still transmits.</param>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SendCwAsync(string text, CancellationToken cancellationToken = default);
        /// <summary>Plays a CW keyer memory slot over the air (<c>KY...;</c>).
        /// The radio transmits  -  make sure that is what you want.</summary>
        /// <param name="slot">Slot number; clamped to 1-5.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                PlayKeyerMemoryAsync(int slot, CancellationToken cancellationToken = default);
        /// <summary>Reads a CW keyer memory slot's message (<c>KM...;</c>  -  variable-length reply).</summary>
        /// <param name="slot">Slot number; clamped to 1-5.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The stored message, trimmed.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<string>        GetKeyerMemoryAsync(int slot, CancellationToken cancellationToken = default);
        /// <summary>Writes a CW keyer memory slot's message (<c>KM...;</c>).</summary>
        /// <param name="slot">Slot number; clamped to 1-5.</param>
        /// <param name="msg">The message; truncated to 50 characters. Must not be null.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="ArgumentNullException"><paramref name="msg"/> is null.</exception>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetKeyerMemoryAsync(int slot, string msg, CancellationToken cancellationToken = default);

        // ---------------- VOX ----------------

        /// <summary>Reads whether VOX (voice-operated TX) is enabled (<c>VX;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when VOX is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetVoxAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns VOX on or off (<c>VX...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetVoxAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads the VOX gain (<c>VG;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Gain, 0-100.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetVoxGainAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the VOX gain (<c>VG...;</c>).</summary>
        /// <param name="level">Gain; clamped to 0-100.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetVoxGainAsync(int level, CancellationToken cancellationToken = default);
        /// <summary>Reads the VOX delay (<c>VD;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>Delay in milliseconds.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetVoxDelayAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the VOX delay (<c>VD...;</c>).</summary>
        /// <param name="ms">Delay in milliseconds; clamped to 0-3000.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetVoxDelayAsync(int ms, CancellationToken cancellationToken = default);

        // ---------------- Speech processor ----------------

        /// <summary>Reads whether the speech processor is enabled (<c>PR0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when the processor is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetSpeechProcessorAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns the speech processor on or off (<c>PR0...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetSpeechProcessorAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads the speech processor level (<c>PL;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The level, 0-100.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetSpeechProcessorLevelAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the speech processor level (<c>PL...;</c>).</summary>
        /// <param name="level">Level; clamped to 0-100.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetSpeechProcessorLevelAsync(int level, CancellationToken cancellationToken = default);

        // ---------------- Clarifier ----------------

        /// <summary>Reads the clarifier (RIT) state and offset  -  decoded from
        /// the <c>IF;</c> frame (the FT-891 has no <c>CF</c> command).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><c>On</c> plus the signed <c>OffsetHz</c>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<(bool On, int OffsetHz)> GetClarifierAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the clarifier (RIT) state and offset
        /// (<c>RT...;</c> on/off, then <c>RC;</c> clear + <c>RU...;</c>/<c>RD...;</c> step).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="offsetHz">Signed offset in Hz, -9999...+9999.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetClarifierAsync(bool on, int offsetHz, CancellationToken cancellationToken = default);
        /// <summary>Steps the clarifier offset up (<c>RU...;</c>).</summary>
        /// <param name="steps">Number of steps to move.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                ClarifierUpAsync(int steps, CancellationToken cancellationToken = default);
        /// <summary>Steps the clarifier offset down (<c>RD...;</c>).</summary>
        /// <param name="steps">Number of steps to move.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                ClarifierDownAsync(int steps, CancellationToken cancellationToken = default);
        /// <summary>Clears the clarifier offset back to zero (<c>RC;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                ClarifierClearAsync(CancellationToken cancellationToken = default);

        // ---------------- CTCSS ----------------

        /// <summary>Reads whether CTCSS tone operation is enabled (<c>CT0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when CTCSS is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetCtcssAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns CTCSS tone operation on or off (<c>CT0...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetCtcssAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads the selected CTCSS tone number (<c>CN00;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The tone table index, 0-49.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetCtcssDcsNumberAsync(CancellationToken cancellationToken = default);
        /// <summary>Selects a CTCSS tone by table number (<c>CN00...;</c>).</summary>
        /// <param name="n">Tone table index; clamped to 0-49.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetCtcssDcsNumberAsync(int n, CancellationToken cancellationToken = default);
        /// <summary>Reads the repeater shift direction (<c>OS0;</c>). The
        /// offset magnitude is a radio menu setting, not a CAT parameter.</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The current <see cref="RepeaterShift"/>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<RepeaterShift> GetRepeaterShiftAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the repeater shift direction (<c>OS0...;</c>).</summary>
        /// <param name="shift">The shift direction.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetRepeaterShiftAsync(RepeaterShift shift, CancellationToken cancellationToken = default);

        // ---------------- Scan ----------------

        /// <summary>Reads the scan state (<c>SC;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The current <see cref="ScanMode"/>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<ScanMode>      GetScanModeAsync(CancellationToken cancellationToken = default);
        /// <summary>Starts or stops scanning (<c>SC...;</c>).</summary>
        /// <param name="mode">The scan mode: off, up, or down.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetScanModeAsync(ScanMode mode, CancellationToken cancellationToken = default);

        // ---------------- Meters / Status ----------------

        /// <summary>Reads the S-meter (<c>SM0;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The raw S-meter reading, 0-255 (see <see cref="MeterScale"/> for conversions).</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<int>           GetSMeterAsync(CancellationToken cancellationToken = default);
        /// <summary>Reads one of the radio's meters (<c>RM...;</c>): SWR, ALC, power, etc.</summary>
        /// <param name="type">Which meter to read.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>A <see cref="MeterReading"/> with the raw 0-255 value
        /// (see <see cref="MeterScale"/> for conversions).</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<MeterReading>  ReadMeterAsync(MeterType type, CancellationToken cancellationToken = default);
        /// <summary>Reads whether the squelch is open (signal present) (<c>BY;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when the channel is busy.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetBusyAsync(CancellationToken cancellationToken = default);
        /// <summary>
        /// Reads the radio's consolidated status: frequency, mode and memory
        /// channel from the <c>IF;</c> frame, plus TX state (<c>TX;</c>) and
        /// split (<c>ST;</c>)  -  three short round-trips (the FT-891's
        /// <c>IF</c> frame does not carry TX or split flags).
        /// </summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>A populated <see cref="RadioInfo"/> (note: its
        /// <see cref="RadioInfo.SMeter"/> is not part of <c>IF;</c> and reads 0).</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<RadioInfo>     GetRadioInfoAsync(CancellationToken cancellationToken = default);
        /// <summary>Reads the radio's identification code (<c>ID;</c>)  -  <c>"0650"</c> for an FT-891.</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The ID string, e.g. <c>"0650"</c>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<string>        GetRadioIdAsync(CancellationToken cancellationToken = default);
        /// <summary>Reads the opposite (non-active) VFO's frequency and mode (<c>OI;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>A <see cref="RadioInfo"/> for the opposite VFO.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<RadioInfo>     GetOppositeVfoInfoAsync(CancellationToken cancellationToken = default);

        // ---------------- Display / UI ----------------

        /// <summary>Reads the display/illumination settings (<c>DA;</c>)  - 
        /// contrast, backlight, LCD and TX/BUSY levels in one frame.</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The current <see cref="DimmerSettings"/>.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<DimmerSettings> GetDimmerAsync(CancellationToken cancellationToken = default);
        /// <summary>Sets the display/illumination settings (<c>DA...;</c>).
        /// All four fields are written together; read first and modify what
        /// you need.</summary>
        /// <param name="settings">The levels to apply; each is clamped to its range. Must not be null.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetDimmerAsync(DimmerSettings settings, CancellationToken cancellationToken = default);
        /// <summary>Reads whether the dial/panel lock is engaged (<c>LK;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when locked.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetLockAsync(CancellationToken cancellationToken = default);
        /// <summary>Engages or releases the dial/panel lock (<c>LK...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to lock.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetLockAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads whether fast tuning step is enabled (<c>FS;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when fast step is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetFastStepAsync(CancellationToken cancellationToken = default);
        /// <summary>Turns fast tuning step on or off (<c>FS...;</c>).</summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetFastStepAsync(bool on, CancellationToken cancellationToken = default);
        /// <summary>Reads whether Auto Information (unsolicited status updates) is enabled (<c>AI;</c>).</summary>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns><see langword="true"/> when AI is on.</returns>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<bool>          GetAutoInformationAsync(CancellationToken cancellationToken = default);
        /// <summary>
        /// Turns Auto Information on or off (<c>AI...;</c>). Caution: when on,
        /// the radio sends unsolicited frames that this library's
        /// command/response engine does not consume.
        /// </summary>
        /// <param name="on"><see langword="true"/> to enable.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                SetAutoInformationAsync(bool on, CancellationToken cancellationToken = default);

        // ---------------- Playback ----------------

        /// <summary>Plays a DVS voice memory slot over the air (<c>PB0...;</c>).</summary>
        /// <param name="slot">Slot number; clamped to 1-5.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                PlaybackAsync(int slot, CancellationToken cancellationToken = default);
        /// <summary>Loads (records into) a DVS voice memory slot (<c>LM0...;</c>).</summary>
        /// <param name="slot">Slot number; clamped to 1-5.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio to accept the command.</param>
        /// <exception cref="FT891Exception">The command could not be sent.</exception>
        Task                LoadMessageAsync(int slot, CancellationToken cancellationToken = default);

        // ---------------- Raw ----------------

        /// <summary>
        /// Sends a raw CAT command and returns the raw response  -  the escape
        /// hatch for commands not covered by a typed method. A missing
        /// trailing <c>';'</c> is appended automatically.
        /// </summary>
        /// <param name="command">The CAT command, e.g. <c>"FA;"</c>. Must not be null.</param>
        /// <param name="expectedBytes">Response bytes to read; 0 = none;
        /// -1 = look up from <see cref="CatSpec.ResponseLength"/>.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.</param>
        /// <returns>The raw ASCII response, or an empty string for set-only commands.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="command"/> is null.</exception>
        /// <exception cref="FT891Exception">The radio could not be read.</exception>
        Task<string>        SendRawCommandAsync(string command, int expectedBytes = -1,
                                                CancellationToken cancellationToken = default);
    }
}
