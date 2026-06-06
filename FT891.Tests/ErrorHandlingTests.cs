using System;
using System.IO;
using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// The one-exception-type contract: every runtime failure escaping the
    /// library is an FT891Exception with a descriptive message and the
    /// original error as InnerException — and never a double-wrapped one.
    /// Argument-validation errors stay as plain ArgumentNullExceptions.
    /// </summary>
    public class ErrorHandlingTests
    {
        // A transport whose Open() always fails, to exercise Connect() wrapping.
        private sealed class ThrowingTransport : ICatTransport
        {
            public bool IsOpen => false;
            public void Open() => throw new IOException("port is haunted");
            public void Close() { }
            public void DiscardInBuffer() { }
            public void Write(string data) { }
            public int Read(byte[] buffer, int offset, int count) => 0;
            public void Dispose() { }
        }

        [Fact]
        public async Task Parse_failure_is_wrapped_with_command_and_raw_response()
        {
            var transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0);
            cat.Connect();
            transport.EnqueueResponse("FAxxxxxxxxx;");   // right length (12), unparseable digits

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Contains("FA;", ex.Message);
            Assert.Contains("FAxxxxxxxxx;", ex.Message);
            Assert.IsType<FormatException>(ex.InnerException);
        }

        [Fact]
        public async Task Not_connected_is_wrapped_with_guidance()
        {
            var cat = new FT891Cat(new CapturingTransport());   // never Connect()ed

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Contains("Connect()", ex.Message);
        }

        [Fact]
        public async Task Timeout_is_wrapped_once_not_re_wrapped_by_parse_layer()
        {
            var transport = new CapturingTransport();           // no response enqueued -> timeout
            var cat = new FT891Cat(transport, interCommandDelayMs: 0);
            cat.Connect();

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Contains("FA;", ex.Message);
            Assert.Contains("0/12", ex.Message);                // engine's count-driven message
            Assert.False(ex.InnerException is FT891Exception);  // single wrap, no nesting
        }

        [Fact]
        public void Connect_failure_is_wrapped_with_original_as_inner()
        {
            var cat = new FT891Cat(new ThrowingTransport());

            var ex = Assert.Throws<FT891Exception>(() => cat.Connect());

            Assert.Contains("Could not open", ex.Message);
            Assert.IsType<IOException>(ex.InnerException);
        }

        [Fact]
        public void Disconnect_and_Dispose_never_throw()
        {
            var cat = new FT891Cat(new CapturingTransport());
            cat.Disconnect();   // never opened — still fine
            cat.Dispose();
            cat.Dispose();      // double-Dispose is safe
        }

        [Fact]
        public async Task Argument_validation_stays_standard_not_wrapped()
        {
            var transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0);
            cat.Connect();

            await Assert.ThrowsAsync<ArgumentNullException>(() => cat.SendCwAsync(null));
            await Assert.ThrowsAsync<ArgumentNullException>(() => cat.SetKeyerMemoryAsync(1, null));
            await Assert.ThrowsAsync<ArgumentNullException>(() => cat.SendRawCommandAsync(null));
            Assert.Throws<ArgumentNullException>(() => new FT891Cat((ICatTransport)null));
            Assert.Throws<ArgumentNullException>(() => new FT891Cat((CatSerialEngine)null));
            Assert.Throws<ArgumentNullException>(() => new CatSerialEngine((ICatTransport)null));
        }
    }
}
