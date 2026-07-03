using System;

namespace FT891.Core
{
    /// <summary>
    /// Converts the radio's raw 0-255 meter values (from
    /// <see cref="ICatInterface.GetSMeterAsync"/> and
    /// <see cref="ICatInterface.ReadMeterAsync"/>) into human units.
    /// </summary>
    /// <remarks>
    /// These are <b>approximate</b> piecewise-linear calibrations: Yaesu does
    /// not publish the FT-891's meter transfer functions, so the anchor points
    /// below are pragmatic fits in the spirit of hamlib's rig calibration
    /// tables, chosen so the physically meaningful points (S9, 100 W, SWR
    /// endpoints) land where they should. Callers needing precision should
    /// calibrate against a known reference and map the raw value themselves.
    /// </remarks>
    public static class MeterScale
    {
        // Anchor tables: (raw, value) pairs, raw ascending. Values between
        // anchors are linearly interpolated; raw input clamps to 0-255.
        private static readonly (int Raw, double Value)[] SMeterDb =
            { (0, -54.0), (120, 0.0), (255, 60.0) };          // dB relative to S9
        private static readonly (int Raw, double Value)[] Watts =
            { (0, 0.0), (255, 100.0) };                        // FT-891 rated max
        private static readonly (int Raw, double Value)[] Swr =
            { (0, 1.0), (128, 3.0), (255, 5.0) };              // capped at 5.0

        /// <summary>
        /// Converts a raw S-meter value to dB relative to S9 (negative below
        /// S9, positive above). Anchors: raw 0 = S0 (-54 dB), raw 120 = S9
        /// (0 dB, 6 dB per S-unit below), raw 255 = S9+60.
        /// </summary>
        /// <param name="raw">Raw meter value; clamped to 0-255.</param>
        /// <returns>Approximate signal strength in dB relative to S9.</returns>
        public static double ToSMeterDb(int raw) => Interp(SMeterDb, raw);

        /// <summary>
        /// Formats a raw S-meter value the way an operator would say it:
        /// <c>"S0"</c>...<c>"S9"</c> below/at S9, then <c>"S9+10"</c>,
        /// <c>"S9+20"</c>... (over-range rounded to the nearest 10 dB).
        /// </summary>
        /// <param name="raw">Raw meter value; clamped to 0-255.</param>
        /// <returns>The conventional S-meter reading, e.g. <c>"S5"</c> or <c>"S9+20"</c>.</returns>
        public static string FormatSMeter(int raw)
        {
            double db = ToSMeterDb(raw);
            if (db <= 0)
            {
                int units = (int)Math.Round(9 + db / 6.0);
                return $"S{Math.Max(0, units)}";
            }
            int over = (int)(Math.Round(db / 10.0) * 10);
            return over == 0 ? "S9" : $"S9+{over}";
        }

        /// <summary>
        /// Converts a raw <see cref="MeterType.Power"/> reading to watts.
        /// Linear 0-255 -> 0-100 W (the FT-891's rated maximum)  -  a coarse
        /// estimate, not a calibrated wattmeter.
        /// </summary>
        /// <param name="raw">Raw meter value; clamped to 0-255.</param>
        /// <returns>Approximate RF output power in watts.</returns>
        public static double ToWatts(int raw) => Interp(Watts, raw);

        /// <summary>
        /// Converts a raw <see cref="MeterType.SWR"/> reading to a standing
        /// wave ratio. Anchors: raw 0 = 1.0:1, raw 128 = 3.0:1, raw 255 =
        /// 5.0:1; readings are capped at 5.0 (treat 5.0 as "5.0 or worse").
        /// </summary>
        /// <param name="raw">Raw meter value; clamped to 0-255.</param>
        /// <returns>Approximate SWR, 1.0-5.0.</returns>
        public static double ToSwr(int raw) => Interp(Swr, raw);

        // Clamp raw to the table's range, find the surrounding anchors, lerp.
        private static double Interp((int Raw, double Value)[] table, int raw)
        {
            if (raw <= table[0].Raw) return table[0].Value;
            if (raw >= table[table.Length - 1].Raw) return table[table.Length - 1].Value;

            for (int i = 1; i < table.Length; i++)
            {
                if (raw > table[i].Raw) continue;
                var (r0, v0) = table[i - 1];
                var (r1, v1) = table[i];
                return v0 + (v1 - v0) * (raw - r0) / (double)(r1 - r0);
            }
            return table[table.Length - 1].Value;   // unreachable; keeps the compiler happy
        }
    }
}
