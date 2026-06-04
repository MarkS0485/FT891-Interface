namespace FT891.Core
{
    /// <summary>A single metered value (S-meter, ALC, SWR, ...) read via the RM command.</summary>
    public record MeterReading(MeterType Type, int Value);
}
