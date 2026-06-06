using System.IO.Ports;
using System.Text;

namespace FT891.Core
{
    /// <summary>
    /// Real-hardware transport: an RS-232 / USB serial port wired exactly the
    /// way the FT-891 expects (8 data bits, no parity, two stop bits).
    /// </summary>
    public sealed class SerialPortTransport : ICatTransport
    {
        private readonly SerialPort _port;

        /// <summary>Creates a transport on the given COM port (not opened yet).</summary>
        /// <param name="portName">Serial port name, e.g. <c>"COM3"</c>.</param>
        /// <param name="baudRate">Baud rate; must match the radio's CAT RATE menu setting. Default 38400.</param>
        /// <param name="timeoutMs">Read/write timeout in milliseconds. Default 2000.</param>
        public SerialPortTransport(string portName, int baudRate = 38400, int timeoutMs = 2000)
        {
            _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.Two)
            {
                ReadTimeout  = timeoutMs,
                WriteTimeout = timeoutMs,
                Encoding     = Encoding.ASCII
            };
        }

        /// <inheritdoc/>
        public bool IsOpen => _port.IsOpen;
        /// <inheritdoc/>
        public void Open()  { if (!_port.IsOpen) _port.Open(); }
        /// <inheritdoc/>
        public void Close() { if (_port.IsOpen) _port.Close(); }
        /// <inheritdoc/>
        public void DiscardInBuffer() => _port.DiscardInBuffer();
        /// <inheritdoc/>
        public void Write(string data) => _port.Write(data);
        /// <inheritdoc/>
        public int  Read(byte[] buffer, int offset, int count) => _port.Read(buffer, offset, count);
        /// <summary>Disposes the underlying serial port. Safe to call more than once.</summary>
        public void Dispose() => _port.Dispose();
    }
}
