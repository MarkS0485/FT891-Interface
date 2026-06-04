using System;

namespace FT891.Demo
{
    /// <summary>
    /// Tiny console drawing helpers — colours, bars, a heat-map ramp for the
    /// waterfall, and safe cursor writes. Uses the built-in <see cref="Console"/>
    /// colour API (no ANSI) so it behaves the same in cmd, PowerShell and Windows
    /// Terminal.
    /// </summary>
    internal static class Ui
    {
        public static int Width  => Math.Max(40, Console.WindowWidth);
        public static int Height => Math.Max(20, Console.WindowHeight);

        // Cold→hot ramp for spectrum/waterfall intensity (0..1).
        private static readonly ConsoleColor[] Heat =
        {
            ConsoleColor.Black, ConsoleColor.DarkBlue, ConsoleColor.Blue, ConsoleColor.DarkCyan,
            ConsoleColor.Cyan, ConsoleColor.DarkGreen, ConsoleColor.Green, ConsoleColor.Yellow,
            ConsoleColor.Red, ConsoleColor.White,
        };

        // Grayscale glyphs for the non-colour (selftest) path.
        private const string Ramp = " .:-=+*#%@";

        public static ConsoleColor HeatColor(double intensity)
        {
            int i = (int)Math.Round(Clamp01(intensity) * (Heat.Length - 1));
            return Heat[Math.Max(0, Math.Min(Heat.Length - 1, i))];
        }

        public static char HeatGlyph(double intensity)
        {
            int i = (int)Math.Round(Clamp01(intensity) * (Ramp.Length - 1));
            return Ramp[Math.Max(0, Math.Min(Ramp.Length - 1, i))];
        }

        public static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

        public static void WriteAt(int x, int y, string text, ConsoleColor fg = ConsoleColor.Gray, ConsoleColor bg = ConsoleColor.Black)
        {
            if (y < 0 || y >= Height || x < 0) return;
            if (x + text.Length > Width) text = text.Substring(0, Math.Max(0, Width - x));
            Console.SetCursorPosition(x, y);
            ConsoleColor of = Console.ForegroundColor, ob = Console.BackgroundColor;
            Console.ForegroundColor = fg; Console.BackgroundColor = bg;
            Console.Write(text);
            Console.ForegroundColor = of; Console.BackgroundColor = ob;
        }

        public static void Cell(int x, int y, ConsoleColor bg)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            Console.SetCursorPosition(x, y);
            ConsoleColor ob = Console.BackgroundColor;
            Console.BackgroundColor = bg;
            Console.Write(' ');
            Console.BackgroundColor = ob;
        }

        /// <summary>A horizontal bar like [#####-----] for value/max over the given inner width.</summary>
        public static string Bar(double value, double max, int width)
        {
            int fill = (int)Math.Round(Clamp01(max <= 0 ? 0 : value / max) * width);
            return "[" + new string('#', fill) + new string('-', Math.Max(0, width - fill)) + "]";
        }

        /// <summary>Map a raw S-meter (0..255) to a friendly S-unit label like "S7" or "S9+20".</summary>
        public static string SUnit(int raw)
        {
            if (raw <= 192) return "S" + Math.Min(9, raw / 21);
            int over = (int)((raw - 192) / 63.0 * 60); // ~0..60 dB over S9
            return "S9+" + (over / 10 * 10);
        }

        public static void Title(string text)
        {
            string bar = new string('═', Math.Min(Width - 1, text.Length + 4));
            WriteAt(0, 0, "╔" + bar + "╗", ConsoleColor.DarkCyan);
            WriteAt(0, 1, "║  " + text + "  ║", ConsoleColor.White);
            WriteAt(0, 2, "╚" + bar + "╝", ConsoleColor.DarkCyan);
        }

        public static void SafeClear()
        {
            try { Console.Clear(); } catch { /* redirected output */ }
        }

        /// <summary>
        /// Draw a row of intensities (0..1) as a heat-coloured bar of solid blocks,
        /// grouping equal-colour runs so it stays cheap. Used by the waterfall and
        /// the heatmap.
        /// </summary>
        public static void RenderRow(int x0, int y, double[] vals)
        {
            if (y < 0 || y >= Height) return;
            try { Console.SetCursorPosition(x0, y); } catch { return; }
            ConsoleColor savedFg = Console.ForegroundColor, savedBg = Console.BackgroundColor;
            Console.BackgroundColor = ConsoleColor.Black;

            int i = 0;
            while (i < vals.Length && x0 + i < Width)
            {
                ConsoleColor c = HeatColor(vals[i]);
                int j = i;
                while (j < vals.Length && x0 + j < Width && HeatColor(vals[j]) == c) j++;
                Console.ForegroundColor = c;
                Console.Write(new string('█', j - i));
                i = j;
            }
            Console.ForegroundColor = savedFg;
            Console.BackgroundColor = savedBg;
        }
    }
}
