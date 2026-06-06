namespace FT891.Core
{
    /// <summary>
    /// A single metered value (S-meter, ALC, SWR, ...) read via the
    /// <c>RM</c> command — see <see cref="ICatInterface.ReadMeterAsync"/>.
    /// </summary>
    /// <param name="Type">Which meter the value came from.</param>
    /// <param name="Value">The raw meter reading, 0–255 (uncalibrated; scale depends on the meter).</param>
    public record MeterReading(MeterType Type, int Value);
}
