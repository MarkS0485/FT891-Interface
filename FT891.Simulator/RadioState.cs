using System.Collections.Generic;
using FT891.Core;

namespace FT891.Simulator
{
    /// <summary>
    /// The complete mutable state of the virtual FT-891. READ commands are
    /// formatted out of this object; valid SET commands mutate it. Defaults are
    /// chosen so a READ issued before any SET still returns a well-formed,
    /// parseable frame (exactly as a real radio powers up with sane values).
    /// </summary>
    public sealed class RadioState
    {
        // VFO / frequency
        public long VfoAHz = 14_250_000;
        public long VfoBHz = 7_100_000;

        // Mode
        public OperatingMode Mode = OperatingMode.USB;

        // Memory
        public int MemoryChannel = 1;

        // Power / TX
        public bool PowerOn = true;
        public int  TxPower  = 50;
        public bool Split = false;
        public bool Transmitting = false;
        public bool Mox = false;
        public bool Busy = false;

        // Audio
        public int  AfGain       = 80;
        public int  RfGain       = 20;     // real range 0-30
        public int  MicGain      = 50;
        public bool MonitorOn    = false;  // ML0
        public int  MonitorLevel = 0;      // ML1, 0-100
        public int  SqlLevel     = 0;

        // RF / antenna
        public bool       Attenuator = false;   // single fixed stage (RA0)
        public bool       Preamp = false;
        public TunerState Tuner  = TunerState.Off;

        // DSP / filters
        public AgcMode Agc = AgcMode.Auto;
        public bool NoiseReduction      = false;
        public int  NoiseReductionLevel = 1;
        public bool NoiseBlanker        = false;
        public int  NoiseBlankerLevel   = 1;
        public bool AutoNotch           = false;
        public bool ManualNotch         = false;
        public int  ManualNotchFreq     = 100;   // x10 Hz units, 1-320
        public bool IfShiftOn           = false;
        public int  IfShift             = 0;
        public bool BandwidthOn         = false; // SH on-flag
        public int  Bandwidth           = 0;
        public bool Contour             = false;
        public int  ContourFreq         = 1500;  // Hz, 10-3200

        // CW
        public int         KeySpeed         = 20;
        public int         KeyPitch         = 10;
        public BreakInMode BreakIn          = BreakInMode.Off;
        public int         SemiBreakInDelay = 200;
        public bool        CwSpot           = false;
        public bool        Keyer            = false;
        public readonly string[] KeyerMemory = { "", "", "", "", "" };

        // VOX
        public bool Vox      = false;
        public int  VoxGain  = 50;
        public int  VoxDelay = 500;

        // Speech processor
        public bool SpeechProcessor = false;
        public int  SpeechLevel     = 50;   // PL  -  single 3-digit value

        // Clarifier (RT/XT on-off; RC/RU/RD move the offset)
        public bool RxClarifier     = false;
        public bool TxClarifier     = false;
        public int  ClarifierOffset = 0;

        // CTCSS / repeater
        public bool          Ctcss       = false;
        public int           CtcssNumber = 0;          // 3-digit tone index
        public RepeaterShift Shift       = RepeaterShift.Simplex;

        // Scan
        public ScanMode Scan = ScanMode.Off;

        // Display / UI (DA  -  four 2-digit fields)
        public int  LcdContrast    = 8;
        public int  BacklightLevel = 8;
        public int  LcdLevel       = 8;
        public int  TxBusyLevel    = 8;
        public bool Lock     = false;
        public bool FastStep = false;
        public bool AutoInfo = false;

        // Meters (read-only telemetry)
        public int SMeterRaw   = 0;
        public int MeterValue  = 100;

        // Fallback for any read-only / unmodelled prefix.
        public readonly Dictionary<string, string> Raw = new Dictionary<string, string>();
    }
}
