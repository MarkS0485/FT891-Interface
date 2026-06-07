using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// TimeoutRetryCount: only timeouts retry, the command is re-sent per
    /// attempt, and the final exception names the attempt count.
    /// </summary>
    public class RetryTests
    {
        // Times out (Read returns 0) until the configured number of failing
        // attempts have happened, then serves the canned response.
        private sealed class FlakyTransport : ICatTransport
        {
            private readonly int    _failingAttempts;
            private readonly byte[] _response;
            private int _attempt;
            private int _pos;

            public List<string> Written { get; } = new List<string>();

            public FlakyTransport(int failingAttempts, string response)
            {
                _failingAttempts = failingAttempts;
                _response        = Encoding.ASCII.GetBytes(response);
            }

            public bool IsOpen { get; private set; }
            public void Open()  => IsOpen = true;
            public void Close() => IsOpen = false;
            public void Dispose() { }
            public void DiscardInBuffer() { }
            public void Write(string data) { Written.Add(data); _attempt++; _pos = 0; }

            public int Read(byte[] buffer, int offset, int count)
            {
                if (_attempt <= _failingAttempts) return 0;        // -> timeout
                int n = Math.Min(count, _response.Length - _pos);
                Array.Copy(_response, _pos, buffer, offset, n);
                _pos += n;
                return n;
            }
        }

        // Read always faults with a non-timeout error.
        private sealed class FaultingTransport : ICatTransport
        {
            public List<string> Written { get; } = new List<string>();
            public bool IsOpen { get; private set; }
            public void Open()  => IsOpen = true;
            public void Close() => IsOpen = false;
            public void Dispose() { }
            public void DiscardInBuffer() { }
            public void Write(string data) => Written.Add(data);
            public int Read(byte[] buffer, int offset, int count)
                => throw new IOException("wire fell out");
        }

        [Fact]
        public void Default_is_zero_and_negative_clamps_to_zero()
        {
            var cat = new FT891Cat(new CapturingTransport());
            Assert.Equal(0, cat.TimeoutRetryCount);
            cat.TimeoutRetryCount = -5;
            Assert.Equal(0, cat.TimeoutRetryCount);
            cat.TimeoutRetryCount = 3;
            Assert.Equal(3, cat.TimeoutRetryCount);
        }

        [Fact]
        public async Task Exhausted_retries_write_the_frame_each_attempt_and_report_the_count()
        {
            var transport = new CapturingTransport();              // never responds
            var cat = new FT891Cat(transport, interCommandDelayMs: 0) { TimeoutRetryCount = 2 };
            cat.Connect();

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Equal(3, transport.Written.Count);              // 1 try + 2 retries
            Assert.All(transport.Written, w => Assert.Equal("FA;", w));
            Assert.Contains("after 3 attempts", ex.Message);
            Assert.Contains("no reply", ex.Message);
        }

        [Fact]
        public async Task Recovers_when_a_retry_succeeds()
        {
            var transport = new FlakyTransport(failingAttempts: 1, response: "FA014250000;");
            var cat = new FT891Cat(transport, interCommandDelayMs: 0) { TimeoutRetryCount = 2 };
            cat.Connect();

            long hz = await cat.GetVfoAFrequencyAsync();

            Assert.Equal(14_250_000, hz);
            Assert.Equal(2, transport.Written.Count);              // failed once, then succeeded
        }

        [Fact]
        public async Task Single_attempt_message_keeps_the_original_wording()
        {
            var transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0);   // retry off
            cat.Connect();

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.DoesNotContain("attempts", ex.Message);
            Assert.Contains("no reply", ex.Message);
        }

        [Fact]
        public async Task Partial_reply_is_reported_truthfully()
        {
            var transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0);
            cat.Connect();
            transport.EnqueueResponse("FA0142");                   // 6 bytes, never terminated

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Contains("6 byte(s) received", ex.Message);     // not the old, lying "0/12"
            Assert.Contains("12-byte", ex.Message);
        }

        [Fact]
        public async Task Rejections_retry_like_timeouts_then_surface_as_rejected()
        {
            var transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0) { TimeoutRetryCount = 1 };
            cat.Connect();
            transport.EnqueueResponse("?;");                       // radio rejects the command
            transport.EnqueueResponse("?;");                       // and the retry

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Equal(2, transport.Written.Count);              // 1 try + 1 retry
            Assert.Contains("rejected", ex.Message);
            Assert.Contains("after 2 attempts", ex.Message);
        }

        [Fact]
        public async Task Rejection_recovers_when_a_retry_succeeds()
        {
            var transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0) { TimeoutRetryCount = 2 };
            cat.Connect();
            transport.EnqueueResponse("?;");                       // busy once
            transport.EnqueueResponse("FA014250000;");             // then answers

            Assert.Equal(14_250_000, await cat.GetVfoAFrequencyAsync());
            Assert.Equal(2, transport.Written.Count);
        }

        [Fact]
        public async Task Transport_faults_do_not_retry()
        {
            var transport = new FaultingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0) { TimeoutRetryCount = 5 };
            cat.Connect();

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Single(transport.Written);                      // no second attempt
            Assert.IsType<IOException>(ex.InnerException);
        }

        [Fact]
        public async Task Parse_failures_do_not_retry()
        {
            var transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0) { TimeoutRetryCount = 5 };
            cat.Connect();
            transport.EnqueueResponse("FAxxxxxxxxx;");             // right length, bad digits

            var ex = await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Single(transport.Written);                      // malformed reply is final
            Assert.IsType<FormatException>(ex.InnerException);
        }
    }
}
