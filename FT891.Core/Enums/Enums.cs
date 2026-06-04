namespace FT891.Core
{
    public enum OperatingMode
    {
        LSB = 1, USB = 2, CW = 3, FM = 4, AM = 5,
        RTTY_LSB = 6, CW_R = 7, DATA_LSB = 8,
        RTTY_USB = 9, DATA_FM = 0xA, FM_N = 0xB,
        DATA_USB = 0xC, AM_N = 0xD, C4FM = 0xE
    }

    public enum AgcMode    { Off = 0, Fast = 1, Mid = 2, Slow = 3, Auto = 4 }
    public enum MeterType  { Signal = 1, Center = 2, SWR = 3, ALC = 4, Power = 5, Comp = 6, ID = 7 }
    public enum TunerState { Off = 0, On = 1, Start = 2 }
    public enum ScanMode   { Off = 0, Up = 1, Down = 2 }
    public enum BreakInMode { Off = 0, SemiBreakIn = 1, FullBreakIn = 2 }

    public enum BandSelect
    {
        Band160m = 0, Band80m = 1, Band60m = 2, Band40m = 3,
        Band30m  = 4, Band20m = 5, Band17m = 6, Band15m = 7,
        Band12m  = 8, Band10m = 9, Band6m  = 10, GeneralCoverage = 11
    }
}
