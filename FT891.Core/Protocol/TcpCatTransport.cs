using System;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace FT891.Core
{
    /// <summary>
    /// TCP transport that treats a socket as a virtual serial port. Used to talk
    /// to the FT891.Simulator (a radio-on-a-port) and by the integration tests,
    /// which run the simulator in-process and connect over TCP loopback.
    /// </summary>
    public sealed class TcpCatTransport : ICatTransport
    {
        private readonly string _host;
        private readonly int    _port;
        private readonly int    _timeoutMs;

        private TcpClient     _client;
        private NetworkStream _stream;

        /// <summary>Creates a transport pointed at the given host/port (not connected yet).</summary>
        /// <param name="host">Host name or IP address, e.g. <c>"127.0.0.1"</c>.</param>
        /// <param name="port">TCP port the simulator/radio server listens on.</param>
        /// <param name="timeoutMs">Read/write timeout in milliseconds. Default 2000.</param>
        public TcpCatTransport(string host, int port, int timeoutMs = 2000)
        {
            _host      = host;
            _port      = port;
            _timeoutMs = timeoutMs;
        }

        /// <inheritdoc/>
        public bool IsOpen => _client != null && _client.Connected;

        /// <inheritdoc/>
        public void Open()
        {
            try
            {
                _client = new TcpClient();
                _client.Connect(_host, _port);
                _client.NoDelay = true;
                _stream = _client.GetStream();
                _stream.ReadTimeout  = _timeoutMs;
                _stream.WriteTimeout = _timeoutMs;
            }
            catch
            {
                // Never leave a half-initialized transport behind: a failed
                // Connect would otherwise keep a dead _client around.
                Close();
                throw;
            }
        }

        /// <inheritdoc/>
        public void Close()
        {
            _stream?.Dispose();
            _client?.Close();
            _stream = null;
            _client = null;
        }

        /// <inheritdoc/>
        public void DiscardInBuffer()
        {
            while (_stream != null && _stream.DataAvailable)
                _stream.ReadByte();
        }

        /// <inheritdoc/>
        public void Write(string data)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(data);
            _stream.Write(bytes, 0, bytes.Length);
            _stream.Flush();
        }

        /// <inheritdoc/>
        public int Read(byte[] buffer, int offset, int count)
        {
            try
            {
                return _stream.Read(buffer, offset, count);
            }
            catch (IOException ex) when (ex.InnerException is SocketException se &&
                                        se.SocketErrorCode == SocketError.TimedOut)
            {
                // Surface a read timeout the same way the engine treats a 0-byte
                // read, so "radio said nothing" is always a timeout to the engine.
                throw new TimeoutException("Timed out waiting for a CAT response.", ex);
            }
        }

        /// <summary>Closes and releases the socket. Safe to call more than once.</summary>
        public void Dispose() => Close();
    }
}
