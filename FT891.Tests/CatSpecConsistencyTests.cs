using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    /// <summary>
    /// Pins the <see cref="CatSpec"/> lengths to the answer frames documented
    /// in the Yaesu "FT-891 CAT Operation Reference Book" (1909-C)  -  sample
    /// frames here are written out field-by-field per the manual's grids, so a
    /// disagreement means the table (not the test) is wrong. The engine reads
    /// to the ';' terminator, so these lengths are documentation that must
    /// stay truthful rather than read-loop inputs.
    /// </summary>
    public class CatSpecConsistencyTests
    {
        [Theory]
        [InlineData("FA", "FA014250000;")]   // 12
        [InlineData("FB", "FB007100000;")]   // 12
        [InlineData("MD", "MD02;")]          // 5
        [InlineData("MC", "MC012;")]         // 6
        [InlineData("PC", "PC025;")]         // 6
        [InlineData("RA", "RA01;")]          // 5   -  single fixed attenuator stage
        [InlineData("ID", "ID0650;")]        // 7
        [InlineData("IS", "IS01-0200;")]     // 10
        [InlineData("CO", "CO010500;")]      // 9   -  P2 selector + 4-digit value
        [InlineData("BP", "BP01100;")]       // 8   -  P2 selector + 3-digit value
        [InlineData("PL", "PL050;")]         // 6   -  ONE 3-digit level
        [InlineData("SM", "SM0100;")]        // 7   -  3-digit raw value
        [InlineData("OS", "OS01;")]          // 5   -  shift direction, not an offset
        [InlineData("AC", "AC001;")]         // 6
        [InlineData("ML", "ML1050;")]        // 7
        [InlineData("CN", "CN00012;")]       // 8   -  3-digit tone index
        [InlineData("SH", "SH0114;")]        // 7   -  on flag + 2-digit width
        [InlineData("DA", "DA08080808;")]    // 11  -  four 2-digit display fields
        [InlineData("BY", "BY00;")]          // 5
        [InlineData("TX", "TX0;")]           // 4
        [InlineData("ST", "ST1;")]           // 4
        public void Declared_length_matches_documented_frame_width(string command, string frame)
        {
            Assert.True(CatSpec.ResponseLength.ContainsKey(command), $"'{command}' missing from CatSpec");
            Assert.Equal(frame.Length, CatSpec.ResponseLength[command]);
        }

        [Fact]
        public void Keyer_memory_entry_is_the_54_byte_maximum()
        {
            // KM replies are VARIABLE length  -  "KM" + slot + up to 50 message
            // chars + ';'. The table documents the maximum.
            string longest = "KM1" + new string('X', 50) + ";";
            Assert.Equal(longest.Length, CatSpec.ResponseLength["KM"]);
        }

        [Fact]
        public void IF_status_frame_is_twenty_eight_bytes()
        {
            // Per the 1909-C grid: "IF" + ch(3) + freq(9) + clar sign(1) +
            // clar(4) + RX clar(1) + TX clar(1) + mode(1) + VFO/MEM(1) +
            // CTCSS(1) + "00"(2) + shift(1) + ";" = 28. There is NO TX flag
            // and NO split flag inside IF.
            string ifFrame = "IF" + "025" + "014250000" + "+" + "0000"
                           + "0" + "0" + "2" + "0" + "0" + "00" + "0" + ";";
            Assert.Equal(28, ifFrame.Length);
            Assert.Equal(28, CatSpec.ResponseLength["IF"]);
            Assert.Equal(CatSpec.ResponseLength["IF"], CatSpec.ResponseLength["OI"]);
            Assert.Equal(CatSpec.ResponseLength["IF"], CatSpec.ResponseLength["MR"]);
        }
    }
}
