namespace FT891.Core
{
    /// <summary>
    /// The FT-891's operating modes, with the hex digit values used by the
    /// <c>MD</c> CAT command.
    /// </summary>
    public enum OperatingMode
    {
        /// <summary>Lower sideband voice.</summary>
        LSB = 1,
        /// <summary>Upper sideband voice.</summary>
        USB = 2,
        /// <summary>CW (Morse), normal sideband.</summary>
        CW = 3,
        /// <summary>Frequency modulation voice.</summary>
        FM = 4,
        /// <summary>Amplitude modulation voice.</summary>
        AM = 5,
        /// <summary>RTTY on the lower sideband.</summary>
        RTTY_LSB = 6,
        /// <summary>CW reverse  -  CW received on the opposite (lower) sideband.</summary>
        CW_R = 7,
        /// <summary>Data (e.g. PSK) on the lower sideband.</summary>
        DATA_LSB = 8,
        /// <summary>RTTY on the upper sideband.</summary>
        RTTY_USB = 9,
        /// <summary>Data over FM (e.g. packet).</summary>
        DATA_FM = 0xA,
        /// <summary>Narrow FM voice.</summary>
        FM_N = 0xB,
        /// <summary>Data (e.g. FT8/PSK) on the upper sideband.</summary>
        DATA_USB = 0xC,
        /// <summary>Narrow AM voice.</summary>
        AM_N = 0xD,
        /// <summary>Yaesu C4FM digital voice.</summary>
        C4FM = 0xE
    }

    /// <summary>Receiver AGC (automatic gain control) recovery speed (<c>GT</c> command).</summary>
    public enum AgcMode
    {
        /// <summary>AGC off.</summary>
        Off = 0,
        /// <summary>Fast recovery  -  suits CW and data.</summary>
        Fast = 1,
        /// <summary>Medium recovery.</summary>
        Mid = 2,
        /// <summary>Slow recovery  -  suits SSB voice.</summary>
        Slow = 3,
        /// <summary>The radio picks a speed appropriate to the mode.</summary>
        Auto = 4
    }

    /// <summary>Which of the radio's meters to read with the <c>RM</c> command.</summary>
    public enum MeterType
    {
        /// <summary>Received signal strength (S-meter).</summary>
        Signal = 1,
        /// <summary>FM center-tuning discriminator meter.</summary>
        Center = 2,
        /// <summary>Standing wave ratio while transmitting.</summary>
        SWR = 3,
        /// <summary>Automatic level control (TX audio drive).</summary>
        ALC = 4,
        /// <summary>RF power output while transmitting.</summary>
        Power = 5,
        /// <summary>Speech processor compression level.</summary>
        Comp = 6,
        /// <summary>Final-amplifier drain current.</summary>
        ID = 7
    }

    /// <summary>External antenna tuner control states (<c>AC</c> command).</summary>
    public enum TunerState
    {
        /// <summary>Tuner bypassed.</summary>
        Off = 0,
        /// <summary>Tuner in line.</summary>
        On = 1,
        /// <summary>Begin a tuning cycle (the radio emits a carrier while matching).</summary>
        Start = 2
    }

    /// <summary>Scanner states (<c>SC</c> command).</summary>
    public enum ScanMode
    {
        /// <summary>Scanning stopped.</summary>
        Off = 0,
        /// <summary>Scanning upward in frequency.</summary>
        Up = 1,
        /// <summary>Scanning downward in frequency.</summary>
        Down = 2
    }

    /// <summary>
    /// Repeater shift direction (<c>OS</c> command). The FT-891 reports and
    /// sets the shift <i>direction</i> over CAT; the offset magnitude is a
    /// menu setting, not a CAT parameter.
    /// </summary>
    public enum RepeaterShift
    {
        /// <summary>No shift  -  transmit and receive on the same frequency.</summary>
        Simplex = 0,
        /// <summary>Transmit above the receive frequency.</summary>
        Plus = 1,
        /// <summary>Transmit below the receive frequency.</summary>
        Minus = 2
    }

    /// <summary>CW transmit/receive switching styles (<c>BI</c> command).</summary>
    public enum BreakInMode
    {
        /// <summary>Break-in off  -  PTT or MOX keys the transmitter.</summary>
        Off = 0,
        /// <summary>Semi break-in: TX holds for the hang delay after the last element.</summary>
        SemiBreakIn = 1,
        /// <summary>Full break-in (QSK): receive between every CW element.</summary>
        FullBreakIn = 2
    }

    /// <summary>Ham bands selectable with the <c>BS</c> command.</summary>
    public enum BandSelect
    {
        /// <summary>160 m band (1.8 MHz).</summary>
        Band160m = 0,
        /// <summary>80 m band (3.5 MHz).</summary>
        Band80m = 1,
        /// <summary>60 m band (5 MHz).</summary>
        Band60m = 2,
        /// <summary>40 m band (7 MHz).</summary>
        Band40m = 3,
        /// <summary>30 m band (10 MHz).</summary>
        Band30m = 4,
        /// <summary>20 m band (14 MHz).</summary>
        Band20m = 5,
        /// <summary>17 m band (18 MHz).</summary>
        Band17m = 6,
        /// <summary>15 m band (21 MHz).</summary>
        Band15m = 7,
        /// <summary>12 m band (24 MHz).</summary>
        Band12m = 8,
        /// <summary>10 m band (28 MHz).</summary>
        Band10m = 9,
        /// <summary>6 m band (50 MHz).</summary>
        Band6m = 10,
        /// <summary>General-coverage receive (outside the ham bands).</summary>
        GeneralCoverage = 11
    }
}
