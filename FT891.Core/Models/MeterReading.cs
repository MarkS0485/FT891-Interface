using System.Globalization;

namespace FT891.Core
{
    /// <summary>
    /// A single metered value (S-meter, ALC, SWR, ...) read via the
    /// <c>RM</c> command  -  see <see cref="ICatInterface.ReadMeterAsync"/>.
    /// </summary>
    /// <param name="Type">Which meter the value came from.</param>
    /// <param name="Value">The raw meter reading, 0-255 (uncalibrated; scale depends on the meter).</param>
    public record MeterReading(MeterType Type, int Value)
    {
        /// <summary>
        /// The reading in human units via <see cref="MeterScale"/>  - 
        /// <c>"S9+20"</c> (Signal), <c>"47 W"</c> (Power, nearest watt),
        /// <c>"2.3:1"</c> (SWR)  -  or <c>"{Type} {Value}"</c> raw for meters
        /// without a calibration. Culture-invariant.
        /// </summary>
        /// <returns>The formatted reading.</returns>
        public string ToFormattedString() => Type switch
        {
            MeterType.Signal => MeterScale.FormatSMeter(Value),
            MeterType.Power  => MeterScale.ToWatts(Value).ToString("F0", CultureInfo.InvariantCulture) + " W",
            MeterType.SWR    => MeterScale.ToSwr(Value).ToString("F1", CultureInfo.InvariantCulture) + ":1",
            _                => $"{Type} {Value}",
        };
    }
}
