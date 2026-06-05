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
    public sealed class CatSerialEngine : IDisposable
    {
        private readonly ICatTransport _transport;
        private readonly SemaphoreSlim  _lock = new SemaphoreSlim(1, 1);
        private long _lastCommandTimestamp;   // Stopwatch ticks; 0 = no command sent yet
        private int  _interCommandDelayMs = DefaultInterCommandDelayMs;

        /// <summary>
        /// The stock inter-command gap — the single place the default lives.
        /// Pass a different value to any constructor for the edge cases, tune
        /// <see cref="InterCommandDelayMs"/> at runtime, or let
        /// FT891Cat.InitializeLibraryAsync() calibrate it against the radio.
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

        public bool IsConnected => _transport.IsOpen;

        public CatSerialEngine(ICatTransport transport,
                               int interCommandDelayMs = DefaultInterCommandDelayMs)
        {
            _transport = transport;
            InterCommandDelayMs = interCommandDelayMs;
        }

        public CatSerialEngine(string portName, int baudRate = 38400, int timeoutMs = 2000,
                               int interCommandDelayMs = DefaultInterCommandDelayMs)
            : this(new SerialPortTransport(portName, baudRate, timeoutMs), interCommandDelayMs) { }

        public void Connect()    { if (!_transport.IsOpen) _transport.Open(); }
        public void Disconnect() { if  (_transport.IsOpen) _transport.Close(); }
        public void Dispose()    => _transport.Dispose();

        /// <summary>
        /// Send <paramref name="command"/> and read back exactly the number of bytes
        /// the CAT spec says that command returns.
        /// Pass expectedBytes = 0 for set-only commands that produce no response.
        /// When expectedBytes is omitted (or -1) it is looked up from CatSpec.
        /// </summary>
        public async Task<string> TransceiveAsync(string command, int expectedBytes = -1)
        {
            if (!command.EndsWith(";", StringComparison.Ordinal))
                command += ";";

            if (expectedBytes < 0)
            {
                string key = command.Length >= 2 ? command.Substring(0, 2).ToUpperInvariant() : "";
                expectedBytes = CatSpec.ResponseLength.TryGetValue(key, out int n) ? n : 0;
            }

            await _lock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!_transport.IsOpen)
                    throw new InvalidOperationException("Port not open. Call Connect() first.");

                // Pace back-to-back commands: wait out whatever is left of the
                // inter-command gap since the previous command finished.
                if (InterCommandDelayMs > 0 && _lastCommandTimestamp != 0)
                {
                    int elapsedMs = (int)((Stopwatch.GetTimestamp() - _lastCommandTimestamp)
                                          * 1000 / Stopwatch.Frequency);
                    int remaining = InterCommandDelayMs - elapsedMs;
                    if (remaining > 0)
                        await Task.Delay(remaining).ConfigureAwait(false);
                }

                _transport.DiscardInBuffer();
                _transport.Write(command);

                if (expectedBytes == 0)
                    return string.Empty;

                // Read exactly expectedBytes — count-driven, not delimiter-driven
                var buffer    = new byte[expectedBytes];
                int totalRead = 0;
                while (totalRead < expectedBytes)
                {
                    int n = _transport.Read(buffer, totalRead, expectedBytes - totalRead);
                    if (n == 0)
                        throw new TimeoutException(
                            $"Timeout after {totalRead}/{expectedBytes} bytes for '{command}'");
                    totalRead += n;
                }

                return Encoding.ASCII.GetString(buffer);
            }
            finally
            {
                _lastCommandTimestamp = Stopwatch.GetTimestamp();
                _lock.Release();
            }
        }
    }
}
