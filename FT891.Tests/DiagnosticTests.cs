using System;
using System.Linq;
using System.Threading.Tasks;
using FT891.Core;
using FT891.Simulator;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// RunDiagnosticAsync exercises every read command and reports PASS/FAIL
    /// per function — verified here against the in-process simulator.
    /// </summary>
    public class DiagnosticTests : IDisposable
    {
        private readonly SimulatorServer _server;
        private readonly FT891Cat        _cat;

        public DiagnosticTests()
        {
            _server = new SimulatorServer(port: 0, log: _ => { }); // ephemeral port, quiet
            _server.Start();
            _cat = new FT891Cat(new TcpCatTransport("127.0.0.1", _server.Port, timeoutMs: 2000),
                                interCommandDelayMs: 0);           // loopback needs no pacing
            _cat.Connect();
        }

        public void Dispose()
        {
            _cat.Dispose();
            _server.Dispose();
        }

        [Fact]
        public async Task Every_read_command_passes_against_the_simulator()
        {
            var report = await _cat.RunDiagnosticAsync();

            var failures = report.Where(r => r.Result != "PASS").ToList();
            Assert.True(failures.Count == 0,
                "Failing calls:" + Environment.NewLine +
                string.Join(Environment.NewLine, failures.Select(f => $"  {f.Function}: {f.Result}")));

            // One entry per read command, no duplicates.
            Assert.Equal(report.Count, report.Select(r => r.Function).Distinct().Count());
            Assert.True(report.Count >= 50, $"Expected 50+ checks, got {report.Count}");
        }

        [Fact]
        public async Task Failures_are_reported_per_function_not_thrown()
        {
            _cat.Disconnect();   // every call now fails — port not open

            var report = await _cat.RunDiagnosticAsync();

            Assert.All(report, r => Assert.StartsWith("FAIL — ", r.Result));
            Assert.Contains("InvalidOperationException", report[0].Result);
        }
    }
}
