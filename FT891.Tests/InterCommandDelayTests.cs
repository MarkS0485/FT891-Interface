using System;
using System.Diagnostics;
using System.Threading.Tasks;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// The engine paces consecutive commands: the radio is slower than the
    /// library, so back-to-back command bursts (polling loops) need a minimum
    /// inter-command gap or the radio drops/garbles replies. Timing asserts
    /// are lower-bound only — upper bounds are flaky on busy CI agents.
    /// </summary>
    public class InterCommandDelayTests
    {
        [Fact]
        public void Delay_defaults_to_10ms()
        {
            Assert.Equal(10, CatSerialEngine.DefaultInterCommandDelayMs);
            using (var cat = new FT891Cat(new CapturingTransport()))
                Assert.Equal(CatSerialEngine.DefaultInterCommandDelayMs, cat.InterCommandDelayMs);
        }

        [Fact]
        public void Constructor_accepts_a_manual_delay_for_the_edge_cases()
        {
            using (var cat = new FT891Cat(new CapturingTransport(), interCommandDelayMs: 25))
                Assert.Equal(25, cat.InterCommandDelayMs);
        }

        [Fact]
        public void Negative_delay_clamps_to_zero()
        {
            using (var cat = new FT891Cat(new CapturingTransport(), interCommandDelayMs: -5))
            {
                Assert.Equal(0, cat.InterCommandDelayMs);
                cat.InterCommandDelayMs = -1;
                Assert.Equal(0, cat.InterCommandDelayMs);
            }
        }

        [Fact]
        public async Task Consecutive_commands_are_paced_by_the_configured_delay()
        {
            var transport = new CapturingTransport();
            using (var cat = new FT891Cat(transport))
            {
                cat.InterCommandDelayMs = 50;
                cat.Connect();

                for (int i = 0; i < 3; i++)
                    transport.EnqueueResponse("FA014250000;");

                var sw = Stopwatch.StartNew();
                for (int i = 0; i < 3; i++)
                    await cat.GetVfoAFrequencyAsync();
                sw.Stop();

                // Three commands -> two enforced gaps of 50 ms. Task.Delay can
                // fire marginally early on coarse timers, hence the slack.
                Assert.True(sw.ElapsedMilliseconds >= 80,
                    $"3 commands with a 50 ms gap completed in {sw.ElapsedMilliseconds} ms");
            }
        }

        [Fact]
        public async Task InitializeLibrary_calibrates_delay_from_measured_roundtrips()
        {
            var transport = new CapturingTransport();
            using (var cat = new FT891Cat(transport))
            {
                for (int i = 0; i < 6; i++)              // warm-up + 5 samples
                    transport.EnqueueResponse("ID0650;");

                int delay = await cat.InitializeLibraryAsync(samples: 5);

                Assert.True(cat.IsConnected);            // it connects for you
                Assert.Equal(delay, cat.InterCommandDelayMs);
                // In-memory round-trips are ~0 ms, so ceil(avg) + 1 lands low.
                Assert.InRange(delay, 1, 5);
                Assert.Equal(6, transport.Written.Count);
            }
        }

        [Fact]
        public async Task InitializeLibrary_restores_previous_delay_on_failure()
        {
            var transport = new CapturingTransport();
            using (var cat = new FT891Cat(transport))
            {
                cat.InterCommandDelayMs = 42;
                // No responses enqueued -> the warm-up read times out.
                await Assert.ThrowsAsync<TimeoutException>(() => cat.InitializeLibraryAsync());
                Assert.Equal(42, cat.InterCommandDelayMs);
            }
        }

        [Fact]
        public async Task Zero_delay_disables_pacing()
        {
            var transport = new CapturingTransport();
            using (var cat = new FT891Cat(transport))
            {
                cat.InterCommandDelayMs = 0;
                cat.Connect();

                for (int i = 0; i < 3; i++)
                    transport.EnqueueResponse("FA014250000;");
                for (int i = 0; i < 3; i++)
                    await cat.GetVfoAFrequencyAsync();

                Assert.Equal(3, transport.Written.Count);   // no pacing, still correct
            }
        }
    }
}
