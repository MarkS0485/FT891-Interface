using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// RadioMonitor: background polling raises change events; first poll is a
    /// full baseline; failures surface via MonitorError without killing the
    /// loop. Uses a thread-safe transport fake (the monitor polls from a pool
    /// thread, so the shared CapturingTransport's unsynchronized state is off
    /// limits here).
    /// </summary>
    public class RadioMonitorTests
    {
        // Thread-safe ICatTransport: a prefix-keyed responder so IF;/SM0; can
        // be re-polled indefinitely and swapped between cycles. A missing
        // prefix reads 0 bytes -> engine timeout -> FT891Exception.
        private sealed class LockingCatTransport : ICatTransport
        {
            private readonly object _gate = new object();
            private readonly Dictionary<string, string> _responses = new Dictionary<string, string>();
            private byte[] _current;
            private int _pos;

            public bool IsOpen { get; private set; }
            public void Open() => IsOpen = true;
            public void Close() => IsOpen = false;
            public void Dispose() { }
            public void DiscardInBuffer() { }

            public void SetResponse(string prefix, string frame)
            {
                lock (_gate) _responses[prefix] = frame;
            }

            public void ClearResponse(string prefix)
            {
                lock (_gate) _responses.Remove(prefix);
            }

            public void Write(string data)
            {
                lock (_gate)
                {
                    string prefix = data.Length >= 2 ? data.Substring(0, 2) : data;
                    _current = _responses.TryGetValue(prefix, out var f) && f != null
                               ? Encoding.ASCII.GetBytes(f)
                               : null;
                    _pos = 0;
                }
            }

            public int Read(byte[] buffer, int offset, int count)
            {
                lock (_gate)
                {
                    if (_current == null || _pos >= _current.Length) return 0;
                    int n = Math.Min(count, _current.Length - _pos);
                    Array.Copy(_current, _pos, buffer, offset, n);
                    _pos += n;
                    return n;
                }
            }
        }

        // Build a valid 28-byte IF frame per the real 1909-C grid:
        // channel D3 at 2-4, freq D9 at 5-13, clarifier "+0000" + flags at
        // 14-20, mode hex at 21, then VFO/CTCSS/fixed/shift and ';' at 27.
        // TX and split are NOT part of IF  -  they answer via TX;/ST;.
        private static string If(long freq, OperatingMode mode, int channel)
        {
            string frame = "IF" + channel.ToString("D3") + freq.ToString("D9")
                         + "+0000" + "00" + ((int)mode).ToString("X1") + "000" + "00;";
            Assert.Equal(28, frame.Length);
            return frame;
        }

        // The monitor's GetRadioInfoAsync poll is IF; + TX; + ST;  -  set all three.
        private static void SetStatus(LockingCatTransport transport, long freq, OperatingMode mode,
                                      bool tx, bool split, int channel)
        {
            transport.SetResponse("IF", If(freq, mode, channel));
            transport.SetResponse("TX", tx ? "TX2;" : "TX0;");
            transport.SetResponse("ST", split ? "ST1;" : "ST0;");
        }

        private static string Sm(int raw) => "SM0" + raw.ToString("D3") + ";";

        private static FT891Cat Radio(out LockingCatTransport transport)
        {
            transport = new LockingCatTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0);
            cat.Connect();
            return cat;
        }

        private static async Task WaitFor(SemaphoreSlim gate, string what)
            => Assert.True(await gate.WaitAsync(TimeSpan.FromSeconds(2)), $"timed out waiting for {what}");

        [Fact]
        public void Ctor_null_radio_throws()
            => Assert.Throws<ArgumentNullException>(() => new RadioMonitor(null));

        [Fact]
        public async Task First_poll_raises_full_baseline_and_StateChanged_last()
        {
            using var radio = Radio(out var transport);
            SetStatus(transport, 14_250_000, OperatingMode.USB, tx: false, split: true, channel: 25);

            using var monitor = new RadioMonitor(radio) { PollIntervalMs = 10, UseSynchronizationContext = false };
            long freq = 0; var mode = OperatingMode.LSB; bool? tx = null, split = null; int ch = -1;
            RadioInfo state = null;
            var gate = new SemaphoreSlim(0);
            monitor.FrequencyChanged     += v => freq  = v;
            monitor.ModeChanged          += v => mode  = v;
            monitor.TransmitChanged      += v => tx    = v;
            monitor.SplitChanged         += v => split = v;
            monitor.MemoryChannelChanged += v => ch    = v;
            monitor.StateChanged         += s => { state = s; gate.Release(); };
            monitor.Start();

            await WaitFor(gate, "baseline StateChanged");

            Assert.Equal(14_250_000, freq);                  // every property event fired
            Assert.Equal(OperatingMode.USB, mode);
            Assert.False(tx);
            Assert.True(split);
            Assert.Equal(25, ch);
            Assert.Equal(14_250_000, state.FrequencyHz);     // StateChanged carries the snapshot
            await monitor.StopAsync();
        }

        [Fact]
        public async Task Changed_frequency_raises_FrequencyChanged_but_not_ModeChanged()
        {
            using var radio = Radio(out var transport);
            SetStatus(transport, 14_250_000, OperatingMode.USB, false, false, 1);

            using var monitor = new RadioMonitor(radio) { PollIntervalMs = 10, UseSynchronizationContext = false };
            int freqRaises = 0, modeRaises = 0;
            var gate = new SemaphoreSlim(0);
            monitor.FrequencyChanged += _ => freqRaises++;
            monitor.ModeChanged      += _ => modeRaises++;
            monitor.StateChanged     += _ => gate.Release();
            monitor.Start();

            await WaitFor(gate, "baseline");
            transport.SetResponse("IF", If(7_100_000, OperatingMode.USB, 1));
            await WaitFor(gate, "frequency-change StateChanged");

            Assert.Equal(2, freqRaises);     // baseline + the change
            Assert.Equal(1, modeRaises);     // baseline only
            await monitor.StopAsync();
        }

        [Fact]
        public async Task Unchanged_state_raises_nothing_after_the_baseline()
        {
            using var radio = Radio(out var transport);
            SetStatus(transport, 14_250_000, OperatingMode.USB, false, false, 1);

            using var monitor = new RadioMonitor(radio) { PollIntervalMs = 10, UseSynchronizationContext = false };
            int stateRaises = 0;
            var gate = new SemaphoreSlim(0);
            monitor.StateChanged += _ => { stateRaises++; gate.Release(); };
            monitor.Start();

            await WaitFor(gate, "baseline");
            await Task.Delay(150);           // many further polls of identical state

            Assert.Equal(1, stateRaises);
            await monitor.StopAsync();
        }

        [Fact]
        public async Task SMeter_raises_on_change_only_and_enriches_the_snapshot()
        {
            using var radio = Radio(out var transport);
            SetStatus(transport, 14_250_000, OperatingMode.USB, false, false, 1);
            transport.SetResponse("SM", Sm(100));

            using var monitor = new RadioMonitor(radio)
            { PollIntervalMs = 10, IncludeSMeter = true, UseSynchronizationContext = false };
            var sMeterValues = new List<int>();
            RadioInfo lastState = null;
            var sGate = new SemaphoreSlim(0);
            monitor.SMeterChanged += v => { lock (sMeterValues) sMeterValues.Add(v); sGate.Release(); };
            monitor.StateChanged  += s => lastState = s;
            monitor.Start();

            await WaitFor(sGate, "baseline SMeterChanged");
            transport.SetResponse("SM", Sm(150));
            await WaitFor(sGate, "S-meter change");

            lock (sMeterValues)
            {
                Assert.Equal(100, sMeterValues[0]);
                Assert.Equal(150, sMeterValues[1]);
            }
            Assert.NotNull(lastState);
            Assert.NotEqual(0, lastState.SMeter);     // snapshot carries the live SM0 reading
            await monitor.StopAsync();
        }

        [Fact]
        public async Task Poll_failure_raises_MonitorError_and_the_loop_survives()
        {
            using var radio = Radio(out var transport);   // no IF responder yet -> timeout

            using var monitor = new RadioMonitor(radio) { PollIntervalMs = 10, UseSynchronizationContext = false };
            var errorGate = new SemaphoreSlim(0);
            var stateGate = new SemaphoreSlim(0);
            monitor.MonitorError += _ => errorGate.Release();
            monitor.StateChanged += _ => stateGate.Release();
            monitor.Start();

            await WaitFor(errorGate, "MonitorError");
            SetStatus(transport, 14_250_000, OperatingMode.USB, false, false, 1);
            await WaitFor(stateGate, "recovery StateChanged");   // the loop kept going

            await monitor.StopAsync();
        }

        [Fact]
        public async Task Stop_StopAsync_and_restart_work()
        {
            using var radio = Radio(out var transport);
            SetStatus(transport, 14_250_000, OperatingMode.USB, false, false, 1);

            using var monitor = new RadioMonitor(radio) { PollIntervalMs = 10, UseSynchronizationContext = false };
            var gate = new SemaphoreSlim(0);
            monitor.StateChanged += _ => gate.Release();

            monitor.Start();
            Assert.True(monitor.IsRunning);
            await WaitFor(gate, "first run baseline");
            await monitor.StopAsync();
            Assert.False(monitor.IsRunning);

            monitor.Start();                              // restartable
            await WaitFor(gate, "second run baseline");   // baseline raises again
            await monitor.StopAsync();
        }

        [Fact]
        public void Start_while_running_throws()
        {
            using var radio = Radio(out var transport);
            SetStatus(transport, 14_250_000, OperatingMode.USB, false, false, 1);
            using var monitor = new RadioMonitor(radio) { PollIntervalMs = 10, UseSynchronizationContext = false };
            monitor.Start();
            Assert.Throws<InvalidOperationException>(() => monitor.Start());
            monitor.Stop();
        }

        [Fact]
        public void Start_after_Dispose_throws()
        {
            var monitor = new RadioMonitor(new FT891Cat(new CapturingTransport()));
            monitor.Dispose();
            monitor.Dispose();                            // double-Dispose safe
            Assert.Throws<ObjectDisposedException>(() => monitor.Start());
        }

        [Fact]
        public void Config_setters_throw_while_running_and_interval_clamps()
        {
            using var radio = Radio(out var transport);
            SetStatus(transport, 14_250_000, OperatingMode.USB, false, false, 1);
            using var monitor = new RadioMonitor(radio) { UseSynchronizationContext = false };

            monitor.PollIntervalMs = 1;
            Assert.Equal(RadioMonitor.MinPollIntervalMs, monitor.PollIntervalMs);   // clamps up
            monitor.PollIntervalMs = 500;
            Assert.Equal(500, monitor.PollIntervalMs);

            monitor.Start();
            Assert.Throws<InvalidOperationException>(() => monitor.PollIntervalMs = 100);
            Assert.Throws<InvalidOperationException>(() => monitor.IncludeSMeter = true);
            Assert.Throws<InvalidOperationException>(() => monitor.UseSynchronizationContext = false);
            monitor.Stop();
        }

        private sealed class RecordingContext : SynchronizationContext
        {
            public int Posts;
            public override void Post(SendOrPostCallback d, object state)
            {
                Interlocked.Increment(ref Posts);
                d(state);                                 // run inline for determinism
            }
        }

        [Fact]
        public async Task Events_marshal_through_the_captured_SynchronizationContext()
        {
            using var radio = Radio(out var transport);
            SetStatus(transport, 14_250_000, OperatingMode.USB, false, false, 1);

            var recording = new RecordingContext();
            var previous = SynchronizationContext.Current;
            using var monitor = new RadioMonitor(radio) { PollIntervalMs = 10 };   // UseSynchronizationContext default true
            var gate = new SemaphoreSlim(0);
            monitor.StateChanged += _ => gate.Release();
            try
            {
                SynchronizationContext.SetSynchronizationContext(recording);
                monitor.Start();                          // captures the recording context
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            await WaitFor(gate, "marshalled baseline");
            Assert.True(recording.Posts > 0);             // events went through Post
            await monitor.StopAsync();
        }
    }
}
