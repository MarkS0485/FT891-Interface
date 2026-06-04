using System;
using System.Collections.Generic;
using System.Text;
using FT891.Core;

namespace FT891.Tests
{
    /// <summary>
    /// In-memory <see cref="ICatTransport"/> for format tests: it records every
    /// frame the client writes and serves canned responses back, so we can assert
    /// on the exact command strings FT891Cat builds without any sockets.
    /// </summary>
    internal sealed class CapturingTransport : ICatTransport
    {
        public List<string> Written { get; } = new List<string>();

        private readonly Queue<byte[]> _responses = new Queue<byte[]>();
        private byte[] _current;
        private int    _pos;

        public bool IsOpen { get; private set; }
        public void Open()  => IsOpen = true;
        public void Close() => IsOpen = false;
        public void Dispose() { }
        public void DiscardInBuffer() { }

        public string Last => Written.Count > 0 ? Written[Written.Count - 1] : null;

        public void EnqueueResponse(string response) => _responses.Enqueue(Encoding.ASCII.GetBytes(response));

        public void Write(string data) => Written.Add(data);

        public int Read(byte[] buffer, int offset, int count)
        {
            if (_current == null || _pos >= _current.Length)
            {
                if (_responses.Count == 0) return 0; // -> engine raises TimeoutException
                _current = _responses.Dequeue();
                _pos = 0;
            }
            int n = Math.Min(count, _current.Length - _pos);
            Array.Copy(_current, _pos, buffer, offset, n);
            _pos += n;
            return n;
        }
    }
}
