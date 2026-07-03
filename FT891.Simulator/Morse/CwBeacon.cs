using System;
using System.Collections.Generic;

namespace FT891.Simulator.Morse
{
    /// <summary>
    /// A virtual CW beacon: it takes a block of text, keys it into Morse, and loops
    /// forever. Plugged into the simulator's <c>SignalSource</c>, it makes the
    /// S-meter at one frequency rise and fall with the keying  -  so a client tuned
    /// there sees real, decodable CW, and the scanner/waterfall see a busy CW
    /// channel. This is the transmit side of the Morse feature living in the
    /// simulator; the demo's decoder is the receive side.
    /// </summary>
    public sealed class CwBeacon
    {
        private readonly long[] _endMs;     // cumulative end time of each segment
        private readonly bool[] _keyDown;   // key state of each segment
        private readonly long _loopMs;

        public long FrequencyHz { get; }
        public int Wpm { get; }
        public int PeakSmeter { get; }
        public int ToleranceHz { get; }
        public string SourceText { get; }

        public CwBeacon(long frequencyHz, string text, int wpm = 16, int peakSmeter = 210, int toleranceHz = 200)
        {
            FrequencyHz = frequencyHz;
            Wpm = wpm;
            PeakSmeter = peakSmeter;
            ToleranceHz = toleranceHz;
            SourceText = MorseCode.Sanitize(text);

            List<KeySegment> segs = MorseCode.ToKeyTimeline(SourceText.Length == 0 ? "TEST" : SourceText, wpm);
            _endMs = new long[segs.Count];
            _keyDown = new bool[segs.Count];
            long acc = 0;
            for (int i = 0; i < segs.Count; i++)
            {
                acc += segs[i].DurationMs;
                _endMs[i] = acc;
                _keyDown[i] = segs[i].KeyDown;
            }
            _loopMs = Math.Max(1, acc);
        }

        /// <summary>Is the key down at this absolute time (looped)?</summary>
        public bool KeyDownAt(long timeMs)
        {
            long t = ((timeMs % _loopMs) + _loopMs) % _loopMs;
            int lo = 0, hi = _endMs.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (t < _endMs[mid]) hi = mid; else lo = mid + 1;
            }
            return _keyDown[lo];
        }

        /// <summary>
        /// S-meter contribution at <paramref name="hz"/> and time <paramref name="timeMs"/>:
        /// the keyed peak when on-frequency and the key is down, otherwise 0 (so the
        /// caller can combine it with a band model via Math.Max).
        /// </summary>
        public int SignalAt(long hz, long timeMs)
        {
            if (Math.Abs(hz - FrequencyHz) > ToleranceHz) return 0;
            return KeyDownAt(timeMs) ? PeakSmeter : 0;
        }
    }
}
