namespace FT891.Core
{
    /// <summary>
    /// The display/illumination levels carried by the FT-891's <c>DA</c>
    /// command  -  four 2-digit fields in one frame
    /// (<c>DA</c> P1 P2 P3 P4 <c>;</c>, e.g. <c>"DA08080808;"</c>). The CAT
    /// protocol always reads and writes all four together  -  see
    /// <see cref="ICatInterface.GetDimmerAsync"/> /
    /// <see cref="ICatInterface.SetDimmerAsync"/>.
    /// </summary>
    /// <param name="LcdContrast">LCD contrast (P1), 1-15.</param>
    /// <param name="BacklightLevel">Backlight dimmer (P2), 1-15.</param>
    /// <param name="LcdLevel">LCD dimmer (P3), 0-15.</param>
    /// <param name="TxBusyLevel">TX/BUSY indicator dimmer (P4), 0-15.</param>
    public record DimmerSettings(
        int LcdContrast,
        int BacklightLevel,
        int LcdLevel,
        int TxBusyLevel
    );
}
