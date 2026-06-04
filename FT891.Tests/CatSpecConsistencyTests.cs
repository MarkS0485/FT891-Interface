using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// The engine is count-driven: it reads exactly <see cref="CatSpec"/>.ResponseLength
    /// bytes for each command. These tests pin that the declared lengths match the
    /// real frame widths the client builds and parses — including the five lengths the
    /// Core README notes were corrected from the original single-file source.
    /// </summary>
    public class CatSpecConsistencyTests
    {
        [Theory]
        [InlineData("FA", "FA014250000;")]  // 12  (corrected 13 -> 12)
        [InlineData("FB", "FB007100000;")]  // 12
        [InlineData("MD", "MD02;")]         // 5
        [InlineData("MC", "MC012;")]        // 6
        [InlineData("PC", "PC025;")]        // 6
        [InlineData("RA", "RA12;")]         // 5
        [InlineData("ID", "ID0650;")]       // 7
        [InlineData("IS", "IS01-0200;")]    // 10 (corrected 9 -> 10)
        [InlineData("CF", "CF01+0150;")]    // 10
        [InlineData("CO", "CO0101000050;")] // 13 (corrected 11 -> 13)
        [InlineData("BP", "BP010100;")]     // 9
        [InlineData("PL", "PL050075;")]     // 9
        [InlineData("SM", "SM00100;")]      // 8
        [InlineData("OS", "OS000100000;")]  // 12
        public void Declared_length_matches_real_frame_width(string command, string frame)
        {
            Assert.True(CatSpec.ResponseLength.ContainsKey(command), $"'{command}' missing from CatSpec");
            Assert.Equal(frame.Length, CatSpec.ResponseLength[command]);
        }

        [Fact]
        public void Keyer_memory_frame_is_fifty_four_bytes()
        {
            string km = "KM1" + new string(' ', 50) + ";"; // slot + 50-char message + ';'
            Assert.Equal(54, km.Length);
            Assert.Equal(km.Length, CatSpec.ResponseLength["KM"]); // corrected 55 -> 54
        }

        [Fact]
        public void IF_status_frame_is_thirty_four_bytes()
        {
            // The IF parser reads fields up to index 32, so the frame must be 34
            // bytes wide (corrected 30 -> 34, per the Core README).
            Assert.Equal(34, CatSpec.ResponseLength["IF"]);
        }
    }
}
