using System;
using System.Collections.Generic;
using System.Text;

namespace FT891.Simulator.Morse
{
    /// <summary>One on/off slice of a keyed CW signal.</summary>
    public readonly struct KeySegment
    {
        public readonly int DurationMs;
        public readonly bool KeyDown;
        public KeySegment(int durationMs, bool keyDown) { DurationMs = durationMs; KeyDown = keyDown; }
    }

    /// <summary>
    /// International Morse code, both directions. The tables are the single source
    /// of truth; everything else (encode, decode, the keyed timeline the beacon
    /// transmits) is built on top.
    ///
    /// Standard timing at W words/min: one unit = 1200/W ms. Dit = 1 unit on,
    /// dah = 3; gaps are 1 unit between elements, 3 between letters, 7 between words.
    /// </summary>
    public static class MorseCode
    {
        private static readonly Dictionary<char, string> ToPattern = new Dictionary<char, string>
        {
            ['A'] = ".-",    ['B'] = "-...",  ['C'] = "-.-.",  ['D'] = "-..",
            ['E'] = ".",     ['F'] = "..-.",  ['G'] = "--.",   ['H'] = "....",
            ['I'] = "..",    ['J'] = ".---",  ['K'] = "-.-",   ['L'] = ".-..",
            ['M'] = "--",    ['N'] = "-.",    ['O'] = "---",   ['P'] = ".--.",
            ['Q'] = "--.-",  ['R'] = ".-.",   ['S'] = "...",   ['T'] = "-",
            ['U'] = "..-",   ['V'] = "...-",  ['W'] = ".--",   ['X'] = "-..-",
            ['Y'] = "-.--",  ['Z'] = "--..",
            ['0'] = "-----", ['1'] = ".----", ['2'] = "..---", ['3'] = "...--",
            ['4'] = "....-", ['5'] = ".....", ['6'] = "-....", ['7'] = "--...",
            ['8'] = "---..", ['9'] = "----.",
            ['.'] = ".-.-.-", [','] = "--..--", ['?'] = "..--..", ['/'] = "-..-.",
            ['='] = "-...-",  ['+'] = ".-.-.",  ['-'] = "-....-", [':'] = "---...",
            ['('] = "-.--.",  [')'] = "-.--.-", ['\''] = ".----.", ['"'] = ".-..-.",
            ['@'] = ".--.-.", ['!'] = "-.-.--",
        };

        private static readonly Dictionary<string, char> FromPattern = BuildReverse();

        private static Dictionary<string, char> BuildReverse()
        {
            var d = new Dictionary<string, char>();
            foreach (var kv in ToPattern) d[kv.Value] = kv.Key;
            return d;
        }

        /// <summary>Pattern of dots/dashes for a character, or null if it isn't in Morse.</summary>
        public static string PatternOf(char c)
            => ToPattern.TryGetValue(char.ToUpperInvariant(c), out string p) ? p : null;

        /// <summary>The character a dot/dash pattern decodes to, or '\0' if unknown.</summary>
        public static char CharOf(string pattern)
            => FromPattern.TryGetValue(pattern, out char c) ? c : '\0';

        /// <summary>Unit length in ms for the given speed (1200 / WPM, the standard PARIS timing).</summary>
        public static double UnitMs(int wpm) => 1200.0 / Math.Max(1, wpm);

        /// <summary>
        /// Reduce arbitrary text to something sendable: upper-case, Morse-able
        /// characters only, runs of anything else collapsed to a single space. Keeps
        /// markdown, names and punctuation from derailing the keyer.
        /// </summary>
        public static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            bool lastSpace = false;
            foreach (char raw in text)
            {
                char c = char.ToUpperInvariant(raw);
                if (ToPattern.ContainsKey(c))
                {
                    sb.Append(c);
                    lastSpace = false;
                }
                else if (!lastSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    lastSpace = true;
                }
            }
            return sb.ToString().Trim();
        }

        /// <summary>
        /// Turn text into the on/off timeline a keyer would send at <paramref name="wpm"/>,
        /// with a trailing word gap so it loops cleanly. Text should already be sanitised.
        /// </summary>
        public static List<KeySegment> ToKeyTimeline(string text, int wpm)
        {
            int u = (int)Math.Round(UnitMs(wpm));
            var segs = new List<KeySegment>();
            void Gap(int units) => segs.Add(new KeySegment(units * u, false));
            void Mark(bool dah) => segs.Add(new KeySegment((dah ? 3 : 1) * u, true));

            string[] words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int wi = 0; wi < words.Length; wi++)
            {
                if (wi > 0) Gap(7); // word gap
                string word = words[wi];
                for (int ci = 0; ci < word.Length; ci++)
                {
                    if (ci > 0) Gap(3); // letter gap
                    string pattern = PatternOf(word[ci]);
                    if (pattern == null) continue;
                    for (int ei = 0; ei < pattern.Length; ei++)
                    {
                        if (ei > 0) Gap(1); // element gap
                        Mark(pattern[ei] == '-');
                    }
                }
            }
            Gap(7); // trailing gap so the loop separates from its own start
            return segs;
        }
    }
}
