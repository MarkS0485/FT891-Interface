using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// Wire tracing: LastCommand / LastResponse / LastResponseBytes and the
    /// FrameSent / FrameReceived events expose exactly what crossed the wire.
    /// </summary>
    public class TracingTests
    {
        private static FT891Cat ConnectedCat(out CapturingTransport transport)
        {
            transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0);
            cat.Connect();
            return cat;
        }

        [Fact]
        public void Fresh_client_has_no_trace()
        {
            var cat = new FT891Cat(new CapturingTransport());
            Assert.Null(cat.LastCommand);
            Assert.Null(cat.LastResponse);
            Assert.Null(cat.LastResponseBytes());
        }

        [Fact]
        public async Task Getter_captures_command_response_and_bytes()
        {
            var cat = ConnectedCat(out var transport);
            transport.EnqueueResponse("FA014250000;");

            long hz = await cat.GetVfoAFrequencyAsync();

            Assert.Equal(14_250_000, hz);
            Assert.Equal("FA;", cat.LastCommand);
            Assert.Equal("FA014250000;", cat.LastResponse);
            Assert.Equal(Encoding.ASCII.GetBytes("FA014250000;"), cat.LastResponseBytes());
        }

        [Fact]
        public async Task Setter_leaves_an_empty_response_and_no_FrameReceived()
        {
            var cat = ConnectedCat(out _);
            int received = 0;
            cat.FrameReceived += _ => received++;

            await cat.SetMonitorLevelAsync(100);

            Assert.Equal("ML1100;", cat.LastCommand);
            Assert.Equal(string.Empty, cat.LastResponse);
            Assert.Empty(cat.LastResponseBytes());
            Assert.Equal(0, received);                 // nothing was taken off the wire
        }

        [Fact]
        public async Task Events_fire_in_sent_then_received_order_with_raw_frames()
        {
            var cat = ConnectedCat(out var transport);
            transport.EnqueueResponse("FA014250000;");
            var trace = new List<(string Kind, string Frame)>();
            cat.FrameSent     += f => trace.Add(("TX", f));
            cat.FrameReceived += f => trace.Add(("RX", f));

            await cat.GetVfoAFrequencyAsync();

            Assert.Equal(new[] { ("TX", "FA;"), ("RX", "FA014250000;") }, trace);
        }

        [Fact]
        public async Task Throwing_handler_does_not_fail_the_call()
        {
            var cat = ConnectedCat(out var transport);
            transport.EnqueueResponse("FA014250000;");
            cat.FrameSent     += _ => throw new InvalidOperationException("rude handler");
            cat.FrameReceived += _ => throw new InvalidOperationException("ruder handler");

            long hz = await cat.GetVfoAFrequencyAsync();

            Assert.Equal(14_250_000, hz);
        }

        [Fact]
        public async Task Each_retry_attempt_raises_FrameSent_again()
        {
            var cat = ConnectedCat(out _);                 // never responds -> timeout
            cat.TimeoutRetryCount = 2;
            int sent = 0;
            cat.FrameSent += _ => sent++;

            await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Equal(3, sent);                          // 1 try + 2 retries
        }

        [Fact]
        public async Task Malformed_reply_is_still_captured_in_LastResponse()
        {
            var cat = ConnectedCat(out var transport);
            transport.EnqueueResponse("FAxxxxxxxxx;");      // right length, bad digits

            await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoAFrequencyAsync());

            Assert.Equal("FAxxxxxxxxx;", cat.LastResponse); // see exactly what the radio said
        }

        [Fact]
        public async Task Timed_out_command_leaves_the_previous_response_intact()
        {
            var cat = ConnectedCat(out var transport);
            transport.EnqueueResponse("FA014250000;");
            await cat.GetVfoAFrequencyAsync();              // completes, captured

            await Assert.ThrowsAsync<FT891Exception>(() => cat.GetVfoBFrequencyAsync());

            Assert.Equal("FB;", cat.LastCommand);           // the attempt was written...
            Assert.Equal("FA014250000;", cat.LastResponse); // ...but no reply replaced the last completed one
        }

        [Fact]
        public async Task LastResponseBytes_returns_a_fresh_copy_each_call()
        {
            var cat = ConnectedCat(out var transport);
            transport.EnqueueResponse("FA014250000;");
            await cat.GetVfoAFrequencyAsync();

            byte[] first  = cat.LastResponseBytes();
            first[0] = 0;                                   // mutate the copy
            byte[] second = cat.LastResponseBytes();

            Assert.Equal((byte)'F', second[0]);             // unaffected
        }
    }
}
