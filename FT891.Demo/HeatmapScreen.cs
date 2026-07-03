using System;
using System.Diagnostics;
using System.Threading.Tasks;
using FT891.Core;

namespace FT891.Demo
{
    /// <summary>
    /// A fast scanning heatmap of the whole band. It sweeps the VFO across the band
    /// as fast as CAT allows  -  tune, read S-meter, repeat  -  and stacks each sweep
    /// into a scrolling 2-D picture: frequency across, time down, colour = signal
    /// strength. A max-hold line along the top persists the strongest reading seen
    /// in each column, so even brief traffic leaves a mark.
    ///
    /// Where the waterfall paints the band model directly, this is built entirely
    /// from real CAT reads  -  it's what you'd get pointing a scanner at the band.
    /// </summary>
    internal static class HeatmapScreen
    {
        public static async Task RunAsync(ICatInterface cat, long lowHz, long highHz)
        {
            long restore = await cat.GetVfoAFrequencyAsync().ConfigureAwait(false);

            Ui.SafeClear();
            int left = 2;
            int cols = Math.Max(20, Ui.Width - left - 2);
            int holdY = 5;
            int axisY = 6;
            int mapTop = 7;
            int mapH = Math.Max(3, Ui.Height - mapTop - 2);

            var rows = new double[mapH][];
            for (int i = 0; i < mapH; i++) rows[i] = new double[cols];
            var maxHold = new double[cols];

            long FreqAt(int x) => lowHz + (long)((double)x * (highHz - lowHz) / (cols - 1));

            Ui.Title($"Spectrum Heatmap   -   {lowHz / 1e6:F3} to {highHz / 1e6:F3} MHz (fast CAT scan)");
            Ui.WriteAt(left, axisY,
                $"{lowHz / 1e6:F3}".PadRight(cols / 2) + $"{highHz / 1e6:F3}".PadLeft(cols - cols / 2),
                ConsoleColor.DarkGray);
            Ui.WriteAt(left, Ui.Height - 1, "max-hold on top  newest sweep below it  Esc back", ConsoleColor.DarkGray);

            var sw = Stopwatch.StartNew();
            int sweeps = 0;
            double sweepsPerSec = 0;
            var render = Stopwatch.StartNew();

            while (!Console.KeyAvailable)
            {
                // One fast sweep across the whole band, all via CAT.
                var sweep = new double[cols];
                for (int x = 0; x < cols; x++)
                {
                    await cat.SetVfoAFrequencyAsync(FreqAt(x)).ConfigureAwait(false);
                    double v = await cat.GetSMeterAsync().ConfigureAwait(false) / 255.0;
                    sweep[x] = v;
                    if (v > maxHold[x]) maxHold[x] = v;
                }
                sweeps++;
                if (sw.ElapsedMilliseconds >= 500)
                {
                    sweepsPerSec = sweeps * 1000.0 / sw.ElapsedMilliseconds;
                    sweeps = 0; sw.Restart();
                }

                // Scroll: newest sweep on top of the map.
                for (int i = mapH - 1; i > 0; i--) rows[i] = rows[i - 1];
                rows[0] = sweep;

                if (render.ElapsedMilliseconds >= 60)
                {
                    render.Restart();
                    Ui.WriteAt(left, 3, $"{sweepsPerSec,5:F1} sweeps/s   {cols} bins   peak {Ui.SUnit((int)(Max(maxHold) * 255))}   ",
                               ConsoleColor.Yellow);
                    Ui.RenderRow(left, holdY, maxHold);                       // persistence line
                    for (int r = 0; r < mapH; r++) Ui.RenderRow(left, mapTop + r, rows[r]);
                }
            }
            Console.ReadKey(true);

            await cat.SetVfoAFrequencyAsync(restore).ConfigureAwait(false);
        }

        private static double Max(double[] a)
        {
            double m = 0;
            foreach (double v in a) if (v > m) m = v;
            return m;
        }
    }
}
