namespace FT891.Core
{
    /// <summary>
    /// Snapshot of the radio's high-level state, decoded from an IF/OI/MR frame.
    /// </summary>
    public record RadioInfo(
        long          FrequencyHz,
        OperatingMode Mode,
        bool          IsTransmitting,
        int           SMeter,
        bool          SplitActive,
        int           MemoryChannel
    );
}
