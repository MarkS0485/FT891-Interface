using System;
using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// KeyingPort: the closed-state contract. The Open()/line-driving paths
    /// need a real COM port and are documented as hardware-only  -  these tests
    /// cover everything that doesn't.
    /// </summary>
    public class KeyingPortTests
    {
        [Fact]
        public void Ctor_null_portName_throws()
            => Assert.Throws<ArgumentNullException>(() => new KeyingPort(null));

        [Fact]
        public void IsOpen_false_initially()
        {
            using var port = new KeyingPort("COM254");
            Assert.False(port.IsOpen);
        }

        [Fact]
        public void Lines_read_false_while_closed()
        {
            using var port = new KeyingPort("COM254");
            Assert.False(port.Ptt);
            Assert.False(port.Key);
        }

        [Fact]
        public void Setting_lines_while_closed_throws_FT891Exception()
        {
            using var port = new KeyingPort("COM254");
            var ex1 = Assert.Throws<FT891Exception>(() => port.Ptt = true);
            var ex2 = Assert.Throws<FT891Exception>(() => port.Key = true);
            Assert.Contains("Open()", ex1.Message);
            Assert.Contains("Open()", ex2.Message);
        }

        [Fact]
        public void Close_and_Dispose_never_throw()
        {
            var port = new KeyingPort("COM254");
            port.Close();        // never opened  -  still fine
            port.Close();
            port.Dispose();
            port.Dispose();      // double-Dispose safe
        }
    }
}
