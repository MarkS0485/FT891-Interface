using System;
using System.Threading.Tasks;
using FT891.Core;

namespace FT891.Demo
{
    /// <summary>
    /// "Listen" to the tuned channel and watch the band: a live spectrum across the
    /// tuned frequency ±12 kHz, with a scrolling waterfall underneath — the classic
    /// SDR view, rendered in the console. The spectrum comes from the same band
    /// model that drives the radio's S-meter, so what you see lines up with what the
    /// scanner found.
    /// </summary>
    internal static class WaterfallScreen
    {
        private const long SpanHz = 24_000; // ±12 kHz around centre

        public static async Task RunAsync(ICatInterface cat, BandModel band)
        {
            long center = await cat.GetVfoAFrequencyAsync().ConfigureAwait(false);

            Ui.SafeClear();
            int left = 2;
            int cols = Math.Max(20, Ui.Width - left - 2);
            int specTop = 5;
            int specH = 8;
            int wfTop = specTop + specH + 2;
            int wfH = Math.Max(3, Ui.Height - wfTop - 2);

            var rows = new double[wfH][];
            for (int i = 0; i < wfH; i++) rows[i] = new double[cols];

            long FreqAt(int x) => center - SpanHz / 2 + (long)((double)x * SpanHz / (cols - 1));

            int tick = 0;
            while (!Console.KeyAvailable)
            {
                // New spectrum line from the band model.
                var spec = new double[cols];
                int peakX = 0;
                for (int x = 0; x < cols; x++)
                {
                    spec[x] = band.StrengthAt(FreqAt(x), tick) / 255.0;
                    if (spec[x] > spec[peakX]) peakX = x;
                }

                // Scroll the waterfall down, newest line on top.
                for (int i = wfH - 1; i > 0; i--) rows[i] = rows[i - 1];
                rows[0] = spec;

                // Header.
                Ui.Title($"Waterfall  —  centre {center / 1e6:F4} MHz   span ±{SpanHz / 2000.0:F1} kHz");
                string strong = NearestLabel(band, FreqAt(peakX));
                Ui.WriteAt(left, 3, $"Strongest: {FreqAt(peakX) / 1e6,9:F4} MHz  {Ui.SUnit((int)(spec[peakX] * 255))}  {strong}      ",
                           ConsoleColor.Yellow);

                // Spectrum (vertical bars, top-down).
                for (int r = 0; r < specH; r++)
                {
                    int level = specH - r; // top row needs the tallest bars
                    var rowVals = new double[cols];
                    for (int x = 0; x < cols; x++)
                        rowVals[x] = (spec[x] * specH >= level) ? spec[x] : 0.0;
                    RenderRow(left, specTop + r, rowVals);
                }

                // Frequency axis.
                Ui.WriteAt(left, specTop + specH,
                    $"{FreqAt(0) / 1e6:F3}".PadRight(cols / 2) + $"{FreqAt(cols - 1) / 1e6:F3}".PadLeft(cols - cols / 2),
                    ConsoleColor.DarkGray);

                // Waterfall.
                for (int r = 0; r < wfH; r++) RenderRow(left, wfTop + r, rows[r]);

                Ui.WriteAt(left, Ui.Height - 1, "press any key to return", ConsoleColor.DarkGray);

                tick++;
                await Task.Delay(90).ConfigureAwait(false);
            }
            Console.ReadKey(true);
        }

        /// <summary>Draw a row of intensities, grouping equal-colour runs to keep it cheap.</summary>
        private static void RenderRow(int x0, int y, double[] vals)
        {
            if (y < 0 || y >= Ui.Height) return;
            try { Console.SetCursorPosition(x0, y); } catch { return; }
            ConsoleColor savedFg = Console.ForegroundColor, savedBg = Console.BackgroundColor;
            Console.BackgroundColor = ConsoleColor.Black;

            int i = 0;
            while (i < vals.Length)
            {
                ConsoleColor c = Ui.HeatColor(vals[i]);
                int j = i;
                while (j < vals.Length && Ui.HeatColor(vals[j]) == c) j++;
                Console.ForegroundColor = c;
                Console.Write(new string('█', j - i));
                i = j;
            }
            Console.ForegroundColor = savedFg;
            Console.BackgroundColor = savedBg;
        }

        private static string NearestLabel(BandModel band, long hz)
        {
            foreach (BandModel.Signal s in band.Signals)
                if (Math.Abs(hz - s.CenterHz) <= s.WidthHz * 1.5)
                    return "(" + s.Label + ")";
            return "";
        }
    }
}
