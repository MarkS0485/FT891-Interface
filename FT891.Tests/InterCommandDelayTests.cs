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
            using (var cat = new FT891Cat(new CapturingTransport()))
                Assert.Equal(10, cat.InterCommandDelayMs);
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
