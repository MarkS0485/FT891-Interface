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
        public bool Busy = false;

        // Audio
        public int AfGain       = 80;
        public int RfGain       = 200;
        public int MicGain      = 50;
        public int MonitorLevel = 0;
        public int SqlLevel     = 0;

        // RF / antenna
        public int        RfAttenuator = 0;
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
        public int  ManualNotchFreq     = 10;
        public bool IfShiftOn           = false;
        public int  IfShift             = 0;
        public int  Bandwidth           = 0;
        public bool Contour             = false;
        public int  ContourLevel        = 0;
        public int  ContourBias         = 0;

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
        public int  SpeechInput     = 50;
        public int  SpeechOutput    = 50;

        // Clarifier
        public bool Clarifier       = false;
        public int  ClarifierOffset = 0;

        // CTCSS / repeater
        public bool Ctcss       = false;
        public int  CtcssNumber = 0;
        public int  Offset      = 0;

        // Scan
        public ScanMode Scan = ScanMode.Off;

        // Display / UI
        public int  Dimmer   = 5;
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
