using System;

namespace FT891.Core
{
    /// <summary>
    /// The byte pipe the <see cref="CatSerialEngine"/> talks through.
    /// A real radio uses <see cref="SerialPortTransport"/>; tests and the
    /// virtual-radio simulator use <see cref="TcpCatTransport"/> over loopback.
    /// The engine only ever needs: open, close, flush input, write a frame,
    /// and read an exact number of bytes.
    /// </summary>
    public interface ICatTransport : IDisposable
    {
        bool IsOpen { get; }
        void Open();
        void Close();
        void DiscardInBuffer();
        void Write(string data);
        int  Read(byte[] buffer, int offset, int count);
    }
}
