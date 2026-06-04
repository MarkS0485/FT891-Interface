using System;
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

        public bool IsConnected => _transport.IsOpen;

        public CatSerialEngine(ICatTransport transport) => _transport = transport;

        public CatSerialEngine(string portName, int baudRate = 38400, int timeoutMs = 2000)
            : this(new SerialPortTransport(portName, baudRate, timeoutMs)) { }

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
            finally { _lock.Release(); }
        }
    }
}
