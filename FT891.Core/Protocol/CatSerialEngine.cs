using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Serial engine  —  single Transmit / single Receive
    // -----------------------------------------------------------------

    /// <summary>
    /// The I/O engine beneath <see cref="FT891Cat"/>: serializes access to the
    /// transport, paces consecutive commands, and performs the single
    /// write-then-count-driven-read round-trip that every CAT command shares.
    /// The blocking transport I/O runs off the caller's thread, so an
    /// unresponsive radio never freezes a UI thread. All runtime failures
    /// surface as <see cref="FT891Exception"/>; cancellation surfaces as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    public sealed class CatSerialEngine : IDisposable
    {
        private readonly ICatTransport _transport;
        private readonly SemaphoreSlim  _lock = new SemaphoreSlim(1, 1);
        private long _lastCommandTimestamp;   // Stopwatch ticks; 0 = no command sent yet
        private int  _interCommandDelayMs = DefaultInterCommandDelayMs;
        private int  _timeoutRetryCount;      // 0 = single attempt (historical behavior)

        // Wire-trace state: set at their natural success points inside the
        // lock, so a failed command leaves the previous values intact.
        // Reference assignments are atomic; volatile documents the
        // cross-thread read intent.
        private volatile string _lastCommand;
        private volatile string _lastResponse;
        private volatile byte[] _lastResponseBytes;
        private event Action<string> _frameSent;
        private event Action<string> _frameReceived;

        /// <summary>
        /// The stock inter-command gap — the single place the default lives.
        /// Pass a different value to any constructor for the edge cases, tune
        /// <see cref="InterCommandDelayMs"/> at runtime, or let
        /// <see cref="FT891Cat.InitializeLibraryAsync"/> calibrate it against the radio.
        /// </summary>
        public const int DefaultInterCommandDelayMs = 10;

        /// <summary>
        /// Minimum gap, in milliseconds, enforced between consecutive CAT
        /// commands. The radio is slower than the library: command bursts
        /// (e.g. polling loops) can outrun it and drop or garble replies, so
        /// the engine paces itself by waiting out the remainder of this gap
        /// before each write. Default <see cref="DefaultInterCommandDelayMs"/>;
        /// 0 disables. Negative values clamp to 0.
        /// </summary>
        public int InterCommandDelayMs
        {
            get => _interCommandDelayMs;
            set => _interCommandDelayMs = Math.Max(0, value);
        }

        /// <summary>
        /// Number of extra attempts to make when a command times out before
        /// giving up. 0 (the default) means a single attempt. Only timeouts
        /// retry — parse failures, not-connected, and transport faults fail
        /// immediately. Each retry re-sends the command after the usual
        /// inter-command gap. Negative values clamp to 0.
        /// </summary>
        public int TimeoutRetryCount
        {
            get => _timeoutRetryCount;
            set => _timeoutRetryCount = Math.Max(0, value);
        }

        /// <summary>True while the underlying transport is open.</summary>
        public bool IsConnected => _transport.IsOpen;

        /// <summary>
        /// The last command actually written to the wire (with its trailing
        /// <c>';'</c>), or null before any command has been sent.
        /// </summary>
        public string LastCommand => _lastCommand;

        /// <summary>
        /// The raw reply text of the last <b>completed</b> command — the exact
        /// frame taken off the wire. <see cref="string.Empty"/> after a
        /// set-only command (which produces no reply); null before any
        /// command has completed. A failed command leaves the previous value
        /// intact — except a parse failure, where the reply itself was read
        /// successfully and IS captured here.
        /// </summary>
        public string LastResponse => _lastResponse;

        /// <summary>
        /// A copy of the exact bytes taken off the wire by the last completed
        /// command — empty after a set-only command, null before any command
        /// has completed. Each call returns a fresh copy.
        /// </summary>
        /// <returns>The raw response bytes, or null.</returns>
        public byte[] LastResponseBytes()
        {
            var b = _lastResponseBytes;
            return b == null ? null : (byte[])b.Clone();
        }

        /// <summary>
        /// Raised with each frame as it is sent to the radio (once per
        /// attempt, so retries raise it again). Handlers run on the awaiting
        /// thread inside the engine's lock — keep them fast; exceptions they
        /// throw are ignored.
        /// </summary>
        public event Action<string> FrameSent
        {
            add    { _frameSent += value; }
            remove { _frameSent -= value; }
        }

        /// <summary>
        /// Raised with each raw reply as it is taken off the wire (completed
        /// reads only — never for set-only commands or timed-out attempts).
        /// Handlers run on the awaiting thread inside the engine's lock —
        /// keep them fast; exceptions they throw are ignored.
        /// </summary>
        public event Action<string> FrameReceived
        {
            add    { _frameReceived += value; }
            remove { _frameReceived -= value; }
        }

        // A throwing handler must never corrupt the transaction or get
        // mis-wrapped into an FT891Exception — raises swallow everything.
        private void RaiseSent(string frame)
        {
            var h = _frameSent;
            if (h != null) { try { h(frame); } catch { /* documented: ignored */ } }
        }

        private void RaiseReceived(string frame)
        {
            var h = _frameReceived;
            if (h != null) { try { h(frame); } catch { /* documented: ignored */ } }
        }

        /// <summary>
        /// Creates an engine over an existing transport (serial, TCP, or a
        /// test double).
        /// </summary>
        /// <param name="transport">The transport to drive. Must not be null.</param>
        /// <param name="interCommandDelayMs">
        /// Initial value for <see cref="InterCommandDelayMs"/>.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="transport"/> is null.</exception>
        public CatSerialEngine(ICatTransport transport,
                               int interCommandDelayMs = DefaultInterCommandDelayMs)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            InterCommandDelayMs = interCommandDelayMs;
        }

        /// <summary>
        /// Creates an engine over a <see cref="SerialPortTransport"/> on the
        /// given COM port.
        /// </summary>
        /// <param name="portName">Serial port name, e.g. <c>"COM3"</c>.</param>
        /// <param name="baudRate">Baud rate; must match the radio's CAT RATE menu setting. Default 38400.</param>
        /// <param name="timeoutMs">Read/write timeout in milliseconds. Default 2000.</param>
        /// <param name="interCommandDelayMs">Initial value for <see cref="InterCommandDelayMs"/>.</param>
        public CatSerialEngine(string portName, int baudRate = 38400, int timeoutMs = 2000,
                               int interCommandDelayMs = DefaultInterCommandDelayMs)
            : this(new SerialPortTransport(portName, baudRate, timeoutMs), interCommandDelayMs) { }

        /// <summary>
        /// Opens the underlying transport. Safe to call when already open.
        /// </summary>
        /// <exception cref="FT891Exception">The port or socket could not be opened
        /// (the original error is in <see cref="Exception.InnerException"/>).</exception>
        public void Connect()
        {
            if (_transport.IsOpen) return;
            try { _transport.Open(); }
            catch (FT891Exception) { throw; }
            catch (Exception ex) { throw FT891Exception.ConnectFailed(ex); }
        }

        /// <summary>
        /// Closes the underlying transport. Never throws; safe to call when
        /// already closed.
        /// </summary>
        public void Disconnect()
        {
            try { if (_transport.IsOpen) _transport.Close(); } catch { /* nothing a caller can do */ }
        }

        /// <summary>
        /// Disposes the underlying transport. Never throws; safe to call
        /// more than once.
        /// </summary>
        public void Dispose()
        {
            try { _transport.Dispose(); } catch { /* Dispose must not throw */ }
        }

        /// <summary>
        /// Send <paramref name="command"/> and read back exactly the number of bytes
        /// the CAT spec says that command returns.
        /// Pass <paramref name="expectedBytes"/> = 0 for set-only commands that produce
        /// no response. When <paramref name="expectedBytes"/> is omitted (or -1) it is
        /// looked up from <see cref="CatSpec"/>.
        /// </summary>
        /// <param name="command">The CAT command, e.g. <c>"FA;"</c>. A missing trailing
        /// <c>';'</c> is appended automatically.</param>
        /// <param name="expectedBytes">Number of response bytes to read; 0 = none;
        /// -1 = look up from <see cref="CatSpec.ResponseLength"/>.</param>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.
        /// An in-flight blocking read is never aborted mid-frame, so cancellation
        /// can take up to one transport timeout to take effect.</param>
        /// <returns>The raw ASCII response, or <see cref="string.Empty"/> for
        /// set-only commands.</returns>
        /// <exception cref="FT891Exception">The connection is not open, the radio
        /// did not respond within the timeout (after <see cref="TimeoutRetryCount"/>
        /// extra attempts, if configured), or the transport faulted mid-command
        /// (the original error is in <see cref="Exception.InnerException"/>).</exception>
        /// <exception cref="OperationCanceledException">
        /// <paramref name="cancellationToken"/> was cancelled.</exception>
        public async Task<string> TransceiveAsync(string command, int expectedBytes = -1,
                                                  CancellationToken cancellationToken = default)
        {
            if (!command.EndsWith(";", StringComparison.Ordinal))
                command += ";";

            if (expectedBytes < 0)
            {
                string key = command.Length >= 2 ? command.Substring(0, 2).ToUpperInvariant() : "";
                expectedBytes = CatSpec.ResponseLength.TryGetValue(key, out int n) ? n : 0;
            }

            await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // Inner try/catch funnels every runtime failure into a single
                // FT891Exception (cancellation passes through untouched); the
                // outer finally still always releases the lock and stamps the
                // pacing clock.
                try
                {
                    if (!_transport.IsOpen)
                        throw FT891Exception.NotConnected(command);

                    // Pace back-to-back commands: wait out whatever is left of the
                    // inter-command gap since the previous command finished.
                    if (InterCommandDelayMs > 0 && _lastCommandTimestamp != 0)
                    {
                        int elapsedMs = (int)((Stopwatch.GetTimestamp() - _lastCommandTimestamp)
                                              * 1000 / Stopwatch.Frequency);
                        int remaining = InterCommandDelayMs - elapsedMs;
                        if (remaining > 0)
                            await Task.Delay(remaining, cancellationToken).ConfigureAwait(false);
                    }

                    // The blocking transport calls run on the thread pool so a
                    // slow/unresponsive radio never blocks the caller's thread.
                    // At most one such work item exists per engine (the lock
                    // above serializes commands), so pool usage stays bounded.
                    if (expectedBytes == 0)
                    {
                        _lastCommand = command;
                        RaiseSent(command);
                        await Task.Run(() =>
                        {
                            _transport.DiscardInBuffer();
                            _transport.Write(command);
                        }, cancellationToken).ConfigureAwait(false);
                        // No reply to take off the wire: empty marks completion,
                        // and FrameReceived deliberately does not fire.
                        _lastResponse = string.Empty;
                        _lastResponseBytes = new byte[0];
                        return string.Empty;
                    }

                    // Retry loop: only timeouts come back around. Inside the
                    // blocking lambda every timeout — the engine's own zero-byte
                    // read and the transports' TimeoutExceptions — is raised as a
                    // raw TimeoutException, so this loop has exactly one failure
                    // shape to recognise; the single wrap into FT891Exception
                    // happens in the catch layer below once attempts run out.
                    int attemptsLeft  = TimeoutRetryCount;
                    int attemptNo     = 0;
                    int lastTotalRead = 0;
                    while (true)
                    {
                        attemptNo++;
                        cancellationToken.ThrowIfCancellationRequested();
                        _lastCommand = command;
                        RaiseSent(command);          // once per attempt — retries raise again
                        try
                        {
                            string reply = await Task.Run(() =>
                            {
                                _transport.DiscardInBuffer();
                                _transport.Write(command);

                                // Read exactly expectedBytes — count-driven, not delimiter-driven
                                var buffer    = new byte[expectedBytes];
                                int totalRead = 0;
                                while (totalRead < expectedBytes)
                                {
                                    cancellationToken.ThrowIfCancellationRequested();
                                    int n = _transport.Read(buffer, totalRead, expectedBytes - totalRead);
                                    if (n == 0)
                                    {
                                        lastTotalRead = totalRead;
                                        throw new TimeoutException();
                                    }
                                    totalRead += n;
                                }
                                return Encoding.ASCII.GetString(buffer);
                            }, cancellationToken).ConfigureAwait(false);

                            // Completed read: capture the wire trace on the
                            // awaiting thread (ASCII round-trips 1:1, so this
                            // reproduces the exact bytes read).
                            _lastResponse = reply;
                            _lastResponseBytes = Encoding.ASCII.GetBytes(reply);
                            RaiseReceived(reply);
                            return reply;
                        }
                        catch (TimeoutException) when (attemptsLeft > 0)
                        {
                            attemptsLeft--;
                            if (InterCommandDelayMs > 0)
                                await Task.Delay(InterCommandDelayMs, cancellationToken).ConfigureAwait(false);
                            // loop — the next attempt re-discards and re-writes
                        }
                        catch (TimeoutException ex)
                        {
                            throw FT891Exception.Timeout(command, lastTotalRead, expectedBytes, ex, attemptNo);
                        }
                    }
                }
                catch (FT891Exception)             { throw; }
                catch (OperationCanceledException) { throw; }   // cancellation is not a radio failure
                catch (TimeoutException ex)        { throw FT891Exception.Timeout(command, 0, expectedBytes, ex); }
                catch (Exception ex)               { throw FT891Exception.Transport(command, ex); }
            }
            finally
            {
                _lastCommandTimestamp = Stopwatch.GetTimestamp();
                _lock.Release();
            }
        }
    }
}
