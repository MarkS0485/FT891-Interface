namespace FT891.Core
{
    /// <summary>
    /// Snapshot of the radio's high-level state, decoded from an
    /// <c>IF</c>, <c>OI</c> or <c>MR</c> frame  -  see
    /// <see cref="ICatInterface.GetRadioInfoAsync"/>,
    /// <see cref="ICatInterface.GetOppositeVfoInfoAsync"/> and
    /// <see cref="ICatInterface.ReadMemoryAsync"/>.
    /// </summary>
    /// <param name="FrequencyHz">Operating frequency in Hz.</param>
    /// <param name="Mode">Operating mode.</param>
    /// <param name="IsTransmitting">True while the radio is transmitting (read via <c>TX;</c>  - 
    /// only populated by <see cref="ICatInterface.GetRadioInfoAsync"/>).</param>
    /// <param name="SMeter">Raw S-meter value, 0-255. Known limitation: not part of the
    /// <c>IF</c>/<c>OI</c>/<c>MR</c> frames, so it always reads 0 here  -  use
    /// <see cref="ICatInterface.GetSMeterAsync"/> for a live reading.</param>
    /// <param name="SplitActive">True when split operation (TX on the other VFO) is on.</param>
    /// <param name="MemoryChannel">The memory channel number the frame refers to.</param>
    public record RadioInfo(
        long          FrequencyHz,
        OperatingMode Mode,
        bool          IsTransmitting,
        int           SMeter,
        bool          SplitActive,
        int           MemoryChannel
    )
    {
        /// <summary>
        /// A one-line human summary  -  dial-style frequency, mode and channel,
        /// plus <c>TX</c>/<c>SPLIT</c> flags when active. Culture-invariant.
        /// E.g. <c>"14.250.000  USB  ch 025  TX  SPLIT"</c>.
        /// </summary>
        /// <returns>The formatted summary.</returns>
        public string ToFormattedString()
            => $"{FrequencyHz.ToFormattedString()}  {Mode}  ch {MemoryChannel:D3}"
               + (IsTransmitting ? "  TX" : "")
               + (SplitActive ? "  SPLIT" : "");
    }
}
