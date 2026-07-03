using System;
using System.Threading;
using System.Threading.Tasks;

namespace FT891.Core
{
    /// <summary>
    /// Polls the radio on a background loop and raises change events  -  the
    /// event-driven layer for UI apps. Each cycle reads the consolidated
    /// <c>IF;</c> status frame (one round-trip: frequency, mode, TX, split,
    /// memory channel) and, when <see cref="IncludeSMeter"/> is on, the
    /// S-meter, then raises an event for every value that changed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Channel sharing.</b> The FT-891 has no second CAT channel (its
    /// second USB COM port carries PTT/keying lines  -  see
    /// <see cref="KeyingPort"/>), so the monitor's polls travel down the same
    /// serial channel as your own commands. That is safe and fair by design:
    /// the engine serializes and paces every command behind one lock, so polls
    /// and commands simply interleave. Your calls are never blocked by more
    /// than one in-flight poll command.
    /// </para>
    /// <para>
    /// <b>Events.</b> The first successful poll raises <i>every</i> property
    /// event plus <see cref="StateChanged"/>, so a UI can initialize purely
    /// from events. Events are raised after the poll completes  -  no engine
    /// lock is held  -  so handlers may freely call radio methods. When a
    /// <see cref="SynchronizationContext"/> is present at
    /// <see cref="Start"/> (WinForms/WPF), events are posted through it so
    /// handlers run on the UI thread (disable via
    /// <see cref="UseSynchronizationContext"/>). Exceptions thrown by
    /// handlers are ignored.
    /// </para>
    /// <para>
    /// <b>Resilience.</b> A failed poll raises <see cref="MonitorError"/> and
    /// the loop keeps going  -  a flaky link never silently kills monitoring.
    /// </para>
    /// </remarks>
    public sealed class RadioMonitor : IDisposable
    {
        private readonly ICatInterface _radio;
        private CancellationTokenSource _cts;
        private Task _loop;
        private SynchronizationContext _context;
        private volatile bool _running;
        private bool _disposed;

        private int  _pollIntervalMs = 250;
        private bool _includeSMeter;
        private bool _useSynchronizationContext = true;

        // Diff state  -  owned by the loop.
        private RadioInfo _previous;
        private bool _havePrevious;
        private int  _previousSMeter = -1;   // sentinel: first S-meter always raises

        /// <summary>The smallest accepted <see cref="PollIntervalMs"/>  -  the engine's pacing makes faster loops pointless.</summary>
        public const int MinPollIntervalMs = 10;

        /// <summary>Creates a monitor over an existing client. The monitor does
        /// not own the client  -  disposing the monitor does not disconnect the radio.</summary>
        /// <param name="radio">The radio client to poll. Must not be null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="radio"/> is null.</exception>
        public RadioMonitor(ICatInterface radio)
            => _radio = radio ?? throw new ArgumentNullException(nameof(radio));

        /// <summary>
        /// Approximate gap, in milliseconds, between poll cycles. Default 250;
        /// values below <see cref="MinPollIntervalMs"/> clamp up to it. The
        /// loop is best-effort, not a hard real-time timer.
        /// </summary>
        /// <exception cref="InvalidOperationException">Set while the monitor is running.</exception>
        public int PollIntervalMs
        {
            get => _pollIntervalMs;
            set
            {
                ThrowIfRunning();
                _pollIntervalMs = Math.Max(MinPollIntervalMs, value);
            }
        }

        /// <summary>
        /// When true, each cycle also reads the S-meter (<c>SM0;</c>) and
        /// raises <see cref="SMeterChanged"/> on change; the
        /// <see cref="StateChanged"/> snapshot's <see cref="RadioInfo.SMeter"/>
        /// is then the live reading rather than 0. Default false.
        /// </summary>
        /// <exception cref="InvalidOperationException">Set while the monitor is running.</exception>
        public bool IncludeSMeter
        {
            get => _includeSMeter;
            set { ThrowIfRunning(); _includeSMeter = value; }
        }

        /// <summary>
        /// When true (the default), the <see cref="SynchronizationContext"/>
        /// current at <see cref="Start"/>  -  the UI thread in WinForms/WPF  - 
        /// is captured and events are posted through it. When false (or no
        /// context exists), events fire on a thread-pool thread.
        /// </summary>
        /// <exception cref="InvalidOperationException">Set while the monitor is running.</exception>
        public bool UseSynchronizationContext
        {
            get => _useSynchronizationContext;
            set { ThrowIfRunning(); _useSynchronizationContext = value; }
        }

        /// <summary>True while the polling loop is active.</summary>
        public bool IsRunning => _running;

        /// <summary>Raised when the VFO frequency changes (Hz).</summary>
        public event Action<long> FrequencyChanged;
        /// <summary>Raised when the operating mode changes.</summary>
        public event Action<OperatingMode> ModeChanged;
        /// <summary>Raised when the radio keys or unkeys.</summary>
        public event Action<bool> TransmitChanged;
        /// <summary>Raised when split operation toggles.</summary>
        public event Action<bool> SplitChanged;
        /// <summary>Raised when the memory channel changes.</summary>
        public event Action<int> MemoryChannelChanged;
        /// <summary>Raised when the raw S-meter value (0-255) changes.
        /// Only fires when <see cref="IncludeSMeter"/> is enabled.</summary>
        public event Action<int> SMeterChanged;
        /// <summary>Raised after any of the polled values changed, with the
        /// fresh snapshot  -  always raised on the first successful poll. Fires
        /// after the per-property events of the same cycle.</summary>
        public event Action<RadioInfo> StateChanged;
        /// <summary>Raised when a poll cycle fails. The loop keeps polling  - 
        /// use this to show a connection warning, not to restart anything.</summary>
        public event Action<FT891Exception> MonitorError;

        /// <summary>
        /// Starts the background polling loop. The monitor is restartable:
        /// after <see cref="Stop"/> completes, <see cref="Start"/> may be
        /// called again.
        /// </summary>
        /// <exception cref="InvalidOperationException">The monitor is already running.</exception>
        /// <exception cref="ObjectDisposedException">The monitor has been disposed.</exception>
        public void Start()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RadioMonitor));
            if (_running) throw new InvalidOperationException("The monitor is already running.");

            _context = _useSynchronizationContext ? SynchronizationContext.Current : null;
            _cts = new CancellationTokenSource();
            _havePrevious = false;
            _previousSMeter = -1;
            _running = true;
            _loop = Task.Run(() => RunAsync(_cts.Token));
        }

        /// <summary>
        /// Requests the loop to stop and returns immediately. An in-flight
        /// poll command may take up to one transport timeout to unwind; use
        /// <see cref="StopAsync"/> to await a clean stop. Safe to call when
        /// not running.
        /// </summary>
        public void Stop() => _cts?.Cancel();

        /// <summary>
        /// Requests the loop to stop and waits for it to finish (an in-flight
        /// poll command may take up to one transport timeout to unwind).
        /// </summary>
        /// <returns>A task that completes when the loop has fully stopped.</returns>
        public async Task StopAsync()
        {
            _cts?.Cancel();
            var loop = _loop;
            if (loop != null)
                await loop.ConfigureAwait(false);
        }

        /// <summary>Stops the loop and releases resources. Does not dispose
        /// the radio client. Safe to call more than once.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _cts?.Cancel(); _cts?.Dispose(); } catch { /* Dispose must not throw */ }
        }

        private void ThrowIfRunning()
        {
            if (_running)
                throw new InvalidOperationException("Configure the monitor before Start() or after Stop().");
        }

        private async Task RunAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    try
                    {
                        RadioInfo info = await _radio.GetRadioInfoAsync(ct).ConfigureAwait(false);
                        int sm = _previousSMeter;
                        if (_includeSMeter)
                            sm = await _radio.GetSMeterAsync(ct).ConfigureAwait(false);

                        // The engine lock is released here  -  handlers may
                        // freely issue radio commands of their own.
                        RaiseDiff(info, sm);
                    }
                    catch (OperationCanceledException)
                    {
                        break;                      // Stop()  -  exit quietly
                    }
                    catch (FT891Exception ex)
                    {
                        Post(() => MonitorError?.Invoke(ex));   // surface, keep polling
                    }

                    try { await Task.Delay(_pollIntervalMs, ct).ConfigureAwait(false); }
                    catch (OperationCanceledException) { break; }
                }
            }
            finally
            {
                _running = false;
            }
        }

        private void RaiseDiff(RadioInfo info, int sMeter)
        {
            bool first = !_havePrevious;
            bool changed = first;

            if (first || info.FrequencyHz != _previous.FrequencyHz)
            { Post(() => FrequencyChanged?.Invoke(info.FrequencyHz)); changed = true; }
            if (first || info.Mode != _previous.Mode)
            { Post(() => ModeChanged?.Invoke(info.Mode)); changed = true; }
            if (first || info.IsTransmitting != _previous.IsTransmitting)
            { Post(() => TransmitChanged?.Invoke(info.IsTransmitting)); changed = true; }
            if (first || info.SplitActive != _previous.SplitActive)
            { Post(() => SplitChanged?.Invoke(info.SplitActive)); changed = true; }
            if (first || info.MemoryChannel != _previous.MemoryChannel)
            { Post(() => MemoryChannelChanged?.Invoke(info.MemoryChannel)); changed = true; }

            _previous = info;
            _havePrevious = true;

            if (_includeSMeter)
            {
                if (first || sMeter != _previousSMeter)
                {
                    int value = sMeter;
                    Post(() => SMeterChanged?.Invoke(value));
                    changed = true;
                }
                _previousSMeter = sMeter;
            }

            if (changed)
            {
                RadioInfo snapshot = _includeSMeter ? info with { SMeter = sMeter } : info;
                Post(() => StateChanged?.Invoke(snapshot));
            }
        }

        // Marshal through the captured context when present; always swallow
        // handler exceptions (a rude handler must not kill the loop).
        private void Post(Action raise)
        {
            var ctx = _context;
            if (ctx != null)
                ctx.Post(_ => { try { raise(); } catch { /* documented: ignored */ } }, null);
            else
            {
                try { raise(); } catch { /* documented: ignored */ }
            }
        }
    }
}
