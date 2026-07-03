using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Serial engine   -   single Transmit / single Receive
    // -----------------------------------------------------------------

    /// <summary>
    /// The I/O engine beneath <see cref="FT891Cat"/>: serializes access to the
    /// transport, paces consecutive commands, and performs the single
    /// write-then-read-to-terminator round-trip that every CAT command shares.
    /// Replies are read up to the radio's <c>';'</c> frame terminator, so the
    /// engine never depends on knowing a reply's exact byte count (CAT replies
    /// are variable-length in places, e.g. <c>KM</c>). The blocking transport
    /// I/O runs off the caller's thread, so an unresponsive radio never
    /// freezes a UI thread. All runtime failures surface as
    /// <see cref="FT891Exception"/>; cancellation surfaces as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    public sealed class CatSerialEngine : IDisposable
    {
        // Largest legitimate CAT reply is KM (53 bytes); anything beyond this
        // means the stream is desynchronized, not that the frame is big.
        private const int MaxResponseBytes = 128;

        // Yaesu radios reply "?;" when a command is rejected  -  unknown,
        // malformed, or refused in the current state (e.g. busy tuning).
        private const string RejectReply = "?;";

        // Internal marker so the retry loop can treat a "?;" reply (often a
        // transient busy condition) exactly like a timeout. Never escapes
        // TransceiveAsync.
        private sealed class CommandRejectedException : Exception { }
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
        /// The stock inter-command gap  -  the single place the default lives.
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
        /// Number of extra attempts to make when a command times out or is
        /// rejected (<c>?;</c>  -  often a transient busy condition) before
        /// giving up. 0 (the default) means a single attempt. Parse failures,
        /// not-connected, and transport faults fail immediately. Each retry
        /// re-sends the command after the usual inter-command gap. Negative
        /// values clamp to 0.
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
        /// The raw reply text of the last <b>completed</b> command  -  the exact
        /// frame taken off the wire. <see cref="string.Empty"/> after a
        /// set-only command (which produces no reply); null before any
        /// command has completed. A failed command leaves the previous value
        /// intact  -  except a parse failure, where the reply itself was read
        /// successfully and IS captured here.
        /// </summary>
        public string LastResponse => _lastResponse;

        /// <summary>
        /// A copy of the exact bytes taken off the wire by the last completed
        /// command  -  empty after a set-only command, null before any command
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
        /// thread inside the engine's lock  -  keep them fast; exceptions they
        /// throw are ignored.
        /// </summary>
        public event Action<string> FrameSent
        {
            add    { _frameSent += value; }
            remove { _frameSent -= value; }
        }

        /// <summary>
        /// Raised with each raw reply as it is taken off the wire (completed
        /// reads only  -  never for set-only commands or timed-out attempts).
        /// Handlers run on the awaiting thread inside the engine's lock  - 
        /// keep them fast; exceptions they throw are ignored.
        /// </summary>
        public event Action<string> FrameReceived
        {
            add    { _frameReceived += value; }
            remove { _frameReceived -= value; }
        }

        // A throwing handler must never corrupt the transaction or get
        // mis-wrapped into an FT891Exception  -  raises swallow everything.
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
        /// Send <paramref name="command"/> and, for commands that produce a
        /// reply, read back the radio's answer frame up to and including its
        /// <c>';'</c> terminator.
        /// Pass <paramref name="expectedBytes"/> = 0 for set-only commands that produce
        /// no response. When <paramref name="expectedBytes"/> is omitted (or -1), whether
        /// the command replies is looked up from <see cref="CatSpec"/>.
        /// </summary>
        /// <param name="command">The CAT command, e.g. <c>"FA;"</c>. A missing trailing
        /// <c>';'</c> is appended automatically.</param>
        /// <param name="expectedBytes">0 = set-only command, no reply to read;
        /// any positive value = a reply is expected (read to the <c>';'</c>
        /// terminator  -  the value itself is the documented frame length and is
        /// used only in error messages); -1 = look up from
        /// <see cref="CatSpec.ResponseLength"/> (commands not in the table are
        /// treated as set-only).</param>
        /// <param name="cancellationToken">Cancels the wait for the radio's reply.
        /// An in-flight blocking read is never aborted mid-frame, so cancellation
        /// can take up to one transport timeout to take effect.</param>
        /// <returns>The raw ASCII response including the trailing <c>';'</c>,
        /// or <see cref="string.Empty"/> for set-only commands.</returns>
        /// <exception cref="FT891Exception">The connection is not open, the radio
        /// did not produce a terminated reply within the timeout, or replied
        /// <c>?;</c> (command rejected)  -  both after <see cref="TimeoutRetryCount"/>
        /// extra attempts, if configured  -  or the transport faulted mid-command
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

                    // Retry loop: timeouts and "?;" rejections come back around
                    // (a rejection is frequently transient  -  the radio refusing
                    // a command mid-tune or mid-menu). Inside the blocking
                    // lambda every timeout  -  the engine's own zero-byte read
                    // and the transports' TimeoutExceptions  -  is raised as a
                    // raw TimeoutException with the partial byte count captured
                    // first, so this loop has two failure shapes to recognise;
                    // the single wrap into FT891Exception happens in the catch
                    // layer below once attempts run out.
                    int attemptsLeft  = TimeoutRetryCount;
                    int attemptNo     = 0;
                    int lastTotalRead = 0;
                    while (true)
                    {
                        attemptNo++;
                        cancellationToken.ThrowIfCancellationRequested();
                        _lastCommand = command;
                        RaiseSent(command);          // once per attempt  -  retries raise again
                        try
                        {
                            string reply = await Task.Run(() =>
                            {
                                _transport.DiscardInBuffer();
                                _transport.Write(command);

                                // Read up to the ';' terminator  -  delimiter-driven.
                                // CAT replies vary in length (KM is up to 53
                                // bytes depending on the stored message), so the
                                // terminator is the only reliable frame boundary.
                                var buffer    = new byte[MaxResponseBytes];
                                int totalRead = 0;
                                while (true)
                                {
                                    cancellationToken.ThrowIfCancellationRequested();
                                    int n;
                                    try
                                    {
                                        n = _transport.Read(buffer, totalRead, buffer.Length - totalRead);
                                    }
                                    catch (TimeoutException)
                                    {
                                        // Both transports raise their timeout as a
                                        // throw  -  capture how much of the frame DID
                                        // arrive before re-raising, so the error
                                        // message can report it truthfully.
                                        lastTotalRead = totalRead;
                                        throw;
                                    }
                                    if (n == 0)
                                    {
                                        lastTotalRead = totalRead;
                                        throw new TimeoutException();
                                    }
                                    int terminator = Array.IndexOf(buffer, (byte)';', totalRead, n);
                                    totalRead += n;
                                    if (terminator >= 0)
                                    {
                                        // Anything after the ';' is not ours (e.g.
                                        // an unsolicited AI-mode frame); it stays
                                        // unread and the next command's discard
                                        // clears it.
                                        return Encoding.ASCII.GetString(buffer, 0, terminator + 1);
                                    }
                                    if (totalRead == buffer.Length)
                                        throw new InvalidOperationException(
                                            $"No ';' terminator within {MaxResponseBytes} bytes  -  the CAT stream is desynchronized.");
                                }
                            }, cancellationToken).ConfigureAwait(false);

                            if (reply == RejectReply)
                                throw new CommandRejectedException();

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
                            // loop  -  the next attempt re-discards and re-writes
                        }
                        catch (CommandRejectedException) when (attemptsLeft > 0)
                        {
                            attemptsLeft--;
                            if (InterCommandDelayMs > 0)
                                await Task.Delay(InterCommandDelayMs, cancellationToken).ConfigureAwait(false);
                            // loop  -  the radio may simply have been busy
                        }
                        catch (TimeoutException ex)
                        {
                            throw FT891Exception.Timeout(command, lastTotalRead, expectedBytes, ex, attemptNo);
                        }
                        catch (CommandRejectedException)
                        {
                            throw FT891Exception.Rejected(command, attemptNo);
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
