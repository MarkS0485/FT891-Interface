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
    /// <remarks>
    /// Implementations may throw their native exception types (e.g.
    /// <see cref="System.IO.IOException"/>, <see cref="TimeoutException"/>)  - 
    /// the engine converts everything that escapes a transport into
    /// <see cref="FT891Exception"/> before it reaches the caller.
    /// </remarks>
    public interface ICatTransport : IDisposable
    {
        /// <summary>True while the transport is open and usable.</summary>
        bool IsOpen { get; }

        /// <summary>Opens the transport. Safe to call when already open.</summary>
        void Open();

        /// <summary>Closes the transport. Safe to call when already closed.</summary>
        void Close();

        /// <summary>Discards any unread bytes in the receive buffer.</summary>
        void DiscardInBuffer();

        /// <summary>Writes an ASCII frame to the radio.</summary>
        /// <param name="data">The frame to send, e.g. <c>"FA;"</c>.</param>
        void Write(string data);

        /// <summary>
        /// Reads up to <paramref name="count"/> bytes into
        /// <paramref name="buffer"/> at <paramref name="offset"/>, blocking
        /// until at least one byte arrives or the timeout expires.
        /// </summary>
        /// <param name="buffer">Destination buffer.</param>
        /// <param name="offset">Index in <paramref name="buffer"/> to start writing at.</param>
        /// <param name="count">Maximum number of bytes to read.</param>
        /// <returns>The number of bytes actually read; 0 signals a timeout to the engine.</returns>
        int  Read(byte[] buffer, int offset, int count);
    }
}
