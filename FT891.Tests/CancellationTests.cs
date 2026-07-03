using System;
using System.Threading;
using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// Cancellation surfaces as OperationCanceledException  -  never wrapped
    /// into FT891Exception  -  and stops RunDiagnosticAsync instead of being
    /// logged as dozens of FAIL entries.
    /// </summary>
    public class CancellationTests
    {
        private static FT891Cat ConnectedCat(out CapturingTransport transport)
        {
            transport = new CapturingTransport();
            var cat = new FT891Cat(transport, interCommandDelayMs: 0);
            cat.Connect();
            return cat;
        }

        [Fact]
        public async Task Cancelled_getter_throws_OperationCanceledException_not_FT891Exception()
        {
            var cat = ConnectedCat(out _);
            var cancelled = new CancellationToken(canceled: true);

            var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => cat.GetVfoAFrequencyAsync(cancelled));

            Assert.IsNotType<FT891Exception>(ex);
        }

        [Fact]
        public async Task Cancelled_setter_throws_OperationCanceledException()
        {
            var cat = ConnectedCat(out var transport);
            var cancelled = new CancellationToken(canceled: true);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => cat.SetVfoAFrequencyAsync(14_250_000, cancelled));

            Assert.Empty(transport.Written);   // cancelled before anything hit the wire
        }

        [Fact]
        public async Task SendCw_honours_the_token()
        {
            var cat = ConnectedCat(out var transport);
            var cancelled = new CancellationToken(canceled: true);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => cat.SendCwAsync("CQ CQ CQ", cancelled));

            Assert.Empty(transport.Written);
        }

        [Fact]
        public async Task RunDiagnostic_stops_on_cancellation_instead_of_logging_fails()
        {
            var cat = ConnectedCat(out _);
            var cancelled = new CancellationToken(canceled: true);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => cat.RunDiagnosticAsync(cancelled));
        }

        [Fact]
        public async Task Uncancelled_token_changes_nothing()
        {
            var cat = ConnectedCat(out var transport);
            transport.EnqueueResponse("FA014250000;");

            long hz = await cat.GetVfoAFrequencyAsync(CancellationToken.None);

            Assert.Equal(14_250_000, hz);
        }
    }
}
