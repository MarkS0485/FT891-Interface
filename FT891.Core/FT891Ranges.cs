namespace FT891.Core
{
    /// <summary>
    /// An inclusive integer range with clamp and containment helpers  -  the
    /// building block of <see cref="FT891Ranges"/>.
    /// </summary>
    public readonly struct IntRange
    {
        /// <summary>The inclusive lower bound.</summary>
        public int Min { get; }

        /// <summary>The inclusive upper bound.</summary>
        public int Max { get; }

        /// <summary>Creates a range. <paramref name="min"/> should be <= <paramref name="max"/>.</summary>
        /// <param name="min">The inclusive lower bound.</param>
        /// <param name="max">The inclusive upper bound.</param>
        public IntRange(int min, int max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>Returns <paramref name="value"/> forced into the range.</summary>
        /// <param name="value">The value to clamp.</param>
        /// <returns><paramref name="value"/>, or the nearer bound when outside the range.</returns>
        public int Clamp(int value) => Num.Clamp(value, Min, Max);

        /// <summary>True when <paramref name="value"/> lies inside the range (inclusive).</summary>
        /// <param name="value">The value to test.</param>
        /// <returns>Whether the value is within <see cref="Min"/>-<see cref="Max"/>.</returns>
        public bool Contains(int value) => value >= Min && value <= Max;

        /// <summary>The range as <c>"min-max"</c>, e.g. <c>"5-100"</c>.</summary>
        /// <returns>The formatted range.</returns>
        public override string ToString() => $"{Min}-{Max}";
    }

    /// <summary>
    /// The FT-891's documented value ranges, as used by the
    /// <see cref="ICatInterface"/> setters  -  the single place the limits live.
    /// Setters clamp out-of-range input to these bounds before transmission;
    /// expose them in your own UI (sliders, validation) so values never get
    /// silently adjusted.
    /// </summary>
    public static class FT891Ranges
    {
        /// <summary>TX power in watts (<see cref="ICatInterface.SetTxPowerAsync"/>).</summary>
        public static readonly IntRange TxPowerWatts = new IntRange(5, 100);

        /// <summary>AF (volume) gain (<see cref="ICatInterface.SetAfGainAsync"/>).</summary>
        public static readonly IntRange AfGain = new IntRange(0, 255);

        /// <summary>RF gain (<see cref="ICatInterface.SetRfGainAsync"/>).</summary>
        public static readonly IntRange RfGain = new IntRange(0, 30);

        /// <summary>Microphone gain (<see cref="ICatInterface.SetMicGainAsync"/>).</summary>
        public static readonly IntRange MicGain = new IntRange(0, 100);

        /// <summary>TX monitor level (<see cref="ICatInterface.SetMonitorLevelAsync"/>).</summary>
        public static readonly IntRange MonitorLevel = new IntRange(0, 100);

        /// <summary>Squelch level (<see cref="ICatInterface.SetSqlLevelAsync"/>).</summary>
        public static readonly IntRange SquelchLevel = new IntRange(0, 100);

        /// <summary>DSP noise reduction level (<see cref="ICatInterface.SetNoiseReductionLevelAsync"/>).</summary>
        public static readonly IntRange NoiseReductionLevel = new IntRange(1, 15);

        /// <summary>Noise blanker level (<see cref="ICatInterface.SetNoiseBlankerLevelAsync"/>).</summary>
        public static readonly IntRange NoiseBlankerLevel = new IntRange(0, 10);

        /// <summary>Manual notch frequency setting, x10 Hz steps (<see cref="ICatInterface.SetManualNotchAsync"/>).</summary>
        public static readonly IntRange ManualNotchFrequency = new IntRange(1, 320);

        /// <summary>Contour filter frequency in Hz (<see cref="ICatInterface.SetContourAsync"/>).</summary>
        public static readonly IntRange ContourFrequencyHz = new IntRange(10, 3200);

        /// <summary>CW keyer speed in WPM (<see cref="ICatInterface.SetKeySpeedAsync"/>).</summary>
        public static readonly IntRange KeySpeedWpm = new IntRange(4, 60);

        /// <summary>Semi break-in delay in ms (<see cref="ICatInterface.SetSemiBreakInDelayAsync"/>).</summary>
        public static readonly IntRange SemiBreakInDelayMs = new IntRange(30, 3000);

        /// <summary>VOX gain (<see cref="ICatInterface.SetVoxGainAsync"/>).</summary>
        public static readonly IntRange VoxGain = new IntRange(0, 100);

        /// <summary>VOX delay in ms (<see cref="ICatInterface.SetVoxDelayAsync"/>).</summary>
        public static readonly IntRange VoxDelayMs = new IntRange(30, 3000);

        /// <summary>Speech processor level (<see cref="ICatInterface.SetSpeechProcessorLevelAsync"/>).</summary>
        public static readonly IntRange SpeechProcessorLevel = new IntRange(0, 100);

        /// <summary>CTCSS tone table index (<see cref="ICatInterface.SetCtcssDcsNumberAsync"/>).</summary>
        public static readonly IntRange CtcssDcsNumber = new IntRange(0, 49);

        /// <summary>LCD contrast (<c>DA</c> P1, <see cref="ICatInterface.SetDimmerAsync"/>).</summary>
        public static readonly IntRange LcdContrast = new IntRange(1, 15);

        /// <summary>Backlight dimmer level (<c>DA</c> P2, <see cref="ICatInterface.SetDimmerAsync"/>).</summary>
        public static readonly IntRange BacklightLevel = new IntRange(1, 15);

        /// <summary>LCD dimmer level (<c>DA</c> P3, <see cref="ICatInterface.SetDimmerAsync"/>).</summary>
        public static readonly IntRange DimmerLevel = new IntRange(0, 15);

        /// <summary>TX/BUSY indicator dimmer level (<c>DA</c> P4, <see cref="ICatInterface.SetDimmerAsync"/>).</summary>
        public static readonly IntRange TxBusyLevel = new IntRange(0, 15);

        /// <summary>CW keyer memory slot (<see cref="ICatInterface.GetKeyerMemoryAsync"/> /
        /// <see cref="ICatInterface.SetKeyerMemoryAsync"/>). Distinct from
        /// <see cref="VoiceMemorySlot"/> despite the same bounds.</summary>
        public static readonly IntRange KeyerMemorySlot = new IntRange(1, 5);

        /// <summary>DVS voice memory slot (<see cref="ICatInterface.PlaybackAsync"/> /
        /// <see cref="ICatInterface.LoadMessageAsync"/>). Distinct from
        /// <see cref="KeyerMemorySlot"/> despite the same bounds.</summary>
        public static readonly IntRange VoiceMemorySlot = new IntRange(1, 5);
    }
}
