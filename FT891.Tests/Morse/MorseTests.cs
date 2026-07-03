using System;
using FT891.Simulator.Morse;
using Xunit;

namespace FT891.Tests.Morse
{
    public class MorseTests
    {
        [Theory]
        [InlineData('A', ".-")]
        [InlineData('N', "-.")]
        [InlineData('0', "-----")]
        [InlineData('=', "-...-")]
        public void Pattern_table_is_correct(char c, string pattern)
        {
            Assert.Equal(pattern, MorseCode.PatternOf(c));
            Assert.Equal(char.ToUpperInvariant(c), MorseCode.CharOf(pattern));
        }

        [Fact]
        public void Sanitize_strips_markdown_and_uppercases()
        {
            string s = MorseCode.Sanitize("## Hello *world*  DE M0XYZ\n\n73");
            Assert.Equal("HELLO WORLD DE M0XYZ 73", s);
        }

        [Theory]
        [InlineData("HELLO WORLD")]
        [InlineData("CQ CQ DE M0XYZ ES 73 K")]
        [InlineData("THE LIGHTS WENT OUT = 11 HRS")]
        public void Encode_to_timeline_then_decode_roundtrips(string text)
        {
            string clean = MorseCode.Sanitize(text);
            var timeline = MorseCode.ToKeyTimeline(clean, 20);
            string decoded = MorseDecoder.DecodeTimeline(timeline, MorseCode.UnitMs(20));
            Assert.Equal(clean, decoded);
        }

        [Fact]
        public void Streaming_decoder_handles_ragged_sampling()
        {
            // Decode at a sampling step unrelated to the unit, to mimic jittery polling.
            var timeline = MorseCode.ToKeyTimeline("PARIS DE NESO", 18);
            double u = MorseCode.UnitMs(18);
            var dec = new MorseDecoder(u);
            long t = 0;
            foreach (KeySegment seg in timeline)
            {
                long end = t + seg.DurationMs;
                while (t < end) { dec.Sample(seg.KeyDown, t); t += 7; } // 7 ms steps
            }
            for (int i = 0; i < 16; i++) { dec.Sample(false, t); t += (long)u; }
            dec.Flush();
            Assert.Equal("PARIS DE NESO", dec.Text.TrimEnd());
        }

        [Fact]
        public void Decoder_exposes_raw_morse_symbols_with_letters()
        {
            double u = MorseCode.UnitMs(20);
            var dec = new MorseDecoder(u);
            long t = 0;
            foreach (KeySegment seg in MorseCode.ToKeyTimeline("SOS DE", 20))
            {
                long end = t + seg.DurationMs;
                while (t < end) { dec.Sample(seg.KeyDown, t); t += (long)Math.Max(1, u / 8); }
            }
            for (int i = 0; i < 16; i++) { dec.Sample(false, t); t += (long)u; }
            dec.Flush();

            Assert.Equal("SOS DE", dec.Text.TrimEnd());
            // Streaming leaves a trailing word separator; trim it for the comparison.
            string code = dec.Code.Trim().TrimEnd('/').Trim();
            Assert.Equal("...(S) ---(O) ...(S) / -..(D) .(E)", code);
        }

        [Fact]
        public void Abbreviations_expand_to_plain_english()
        {
            string readable = MorseAbbreviations.Expand("CQ DE M0XYZ ES 73 K");
            Assert.Equal("calling any station this is m0xyz and best regards over", readable);
        }

        [Fact]
        public void Beacon_keys_on_frequency_and_is_silent_off_frequency()
        {
            var beacon = new CwBeacon(14_058_000, "E", wpm: 20, peakSmeter: 200, toleranceHz: 200);
            // 'E' is a single dit, then long gaps  -  so the key is down near t=0.
            Assert.Equal(200, beacon.SignalAt(14_058_000, 0));
            // Far off frequency: nothing, regardless of keying.
            Assert.Equal(0, beacon.SignalAt(14_070_000, 0));
        }

        [Fact]
        public void Beacon_timeline_decodes_back_to_its_source()
        {
            var beacon = new CwBeacon(14_058_000, "DE NESO QTH GB 73", wpm: 16);
            string decoded = MorseDecoder.DecodeTimeline(
                MorseCode.ToKeyTimeline(beacon.SourceText, beacon.Wpm), MorseCode.UnitMs(beacon.Wpm));
            Assert.Equal(beacon.SourceText, decoded);
        }
    }
}
