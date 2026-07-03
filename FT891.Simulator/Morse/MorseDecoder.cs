using System;
using System.Collections.Generic;
using System.Text;

namespace FT891.Simulator.Morse
{
    /// <summary>
    /// A real-time Morse decoder. Feed it the key state (on/off) with a timestamp
    /// whenever you sample the channel  -  e.g. from the radio's S-meter  -  and it
    /// reconstructs dits, dahs and the gaps between them into text.
    ///
    /// It works purely on durations measured against one expected unit length:
    /// a mark under 2 units is a dit, otherwise a dah; a gap of 3 units ends a
    /// letter, 7 ends a word. That tolerance is what lets it ride slightly ragged
    /// sampling.
    /// </summary>
    public sealed class MorseDecoder
    {
        private readonly double _u;
        private readonly StringBuilder _symbol = new StringBuilder(8);
        private readonly StringBuilder _out = new StringBuilder();
        private readonly StringBuilder _code = new StringBuilder();

        private bool _init;
        private bool _state;     // current key state
        private long _lastEdge;  // time of the last transition
        private bool _letterFlushed = true;
        private bool _wordFlushed = true;

        public MorseDecoder(double unitMs) => _u = Math.Max(1.0, unitMs);

        /// <summary>The decoded characters, e.g. "HELLO WORLD".</summary>
        public string Text => _out.ToString();

        /// <summary>The raw Morse with each letter's pattern, e.g. "....(H) .(E) ... / .--(W) ...".</summary>
        public string Code => _code.ToString();

        /// <summary>Sample the key state at time <paramref name="nowMs"/> (a monotonic clock in ms).</summary>
        public void Sample(bool keyOn, long nowMs)
        {
            if (!_init) { _init = true; _state = keyOn; _lastEdge = nowMs; return; }

            if (keyOn != _state)
            {
                long dur = nowMs - _lastEdge;
                if (_state)                                   // a mark just ended
                    _symbol.Append(dur < 2 * _u ? '.' : '-');
                _state = keyOn;
                _lastEdge = nowMs;
                if (!keyOn) { _letterFlushed = false; _wordFlushed = false; } // a new gap begins
            }
            else if (!keyOn)                                  // still in a gap  -  flush on thresholds
            {
                // Classify at the midpoints (element 1u / letter 3u / word 7u) so a
                // slightly-short measurement of an exact gap still lands correctly.
                long gap = nowMs - _lastEdge;
                if (!_letterFlushed && gap >= 2 * _u) { FlushLetter(); _letterFlushed = true; }
                if (!_wordFlushed && gap >= 5 * _u) { AppendSpace(); _wordFlushed = true; }
            }
        }

        /// <summary>Finalise any pending letter (call when the stream ends).</summary>
        public void Flush() => FlushLetter();

        private void FlushLetter()
        {
            if (_symbol.Length == 0) return;
            string pattern = _symbol.ToString();
            char c = MorseCode.CharOf(pattern);
            char ch = c == '\0' ? '?' : c;

            _out.Append(ch);
            if (_code.Length > 0) _code.Append(' ');
            _code.Append(pattern).Append('(').Append(ch).Append(')');

            _symbol.Clear();
        }

        private void AppendSpace()
        {
            if (_out.Length > 0 && _out[_out.Length - 1] != ' ') _out.Append(' ');
            if (_code.Length > 0 && _code[_code.Length - 1] != '/') _code.Append(" /");
        }

        /// <summary>
        /// Decode a complete keyed timeline in one shot (used by tests and the
        /// demo's self-test) by sampling it finely. Returns the decoded text.
        /// </summary>
        public static string DecodeTimeline(IEnumerable<KeySegment> segments, double unitMs)
        {
            var d = new MorseDecoder(unitMs);
            long t = 0;
            int step = Math.Max(1, (int)(unitMs / 8));
            foreach (KeySegment s in segments)
            {
                long end = t + s.DurationMs;
                while (t < end) { d.Sample(s.KeyDown, t); t += step; }
            }
            for (int i = 0; i < 16; i++) { d.Sample(false, t); t += (long)unitMs; } // drain
            d.Flush();
            return d.Text.TrimEnd();
        }
    }
}
