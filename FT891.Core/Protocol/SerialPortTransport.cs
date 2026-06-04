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

        public SerialPortTransport(string portName, int baudRate = 38400, int timeoutMs = 2000)
        {
            _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.Two)
            {
                ReadTimeout  = timeoutMs,
                WriteTimeout = timeoutMs,
                Encoding     = Encoding.ASCII
            };
        }

        public bool IsOpen => _port.IsOpen;
        public void Open()  { if (!_port.IsOpen) _port.Open(); }
        public void Close() { if (_port.IsOpen) _port.Close(); }
        public void DiscardInBuffer() => _port.DiscardInBuffer();
        public void Write(string data) => _port.Write(data);
        public int  Read(byte[] buffer, int offset, int count) => _port.Read(buffer, offset, count);
        public void Dispose() => _port.Dispose();
    }
}
