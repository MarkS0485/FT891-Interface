using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FT891.Core;

namespace FT891.Demo
{
    internal readonly struct Channel
    {
        public readonly long Hz;
        public readonly int Raw;
        public readonly bool Busy;
        public Channel(long hz, int raw, bool busy) { Hz = hz; Raw = raw; Busy = busy; }
    }

    /// <summary>
    /// Band scanner: step the VFO across a range and read the S-meter at each stop  - 
    /// all through the CAT interface, exactly as you'd drive a real radio  -  then show
    /// which channels are busy and which are clear.
    /// </summary>
    internal static class ScannerScreen
    {
        /// <summary>Tune across [low, high] in <paramref name="stepHz"/> steps, reading the meter at each channel.</summary>
        public static async Task<List<Channel>> SweepAsync(ICatInterface cat, long lowHz, long highHz, long stepHz)
        {
            var result = new List<Channel>();
            for (long hz = lowHz; hz <= highHz; hz += stepHz)
            {
                await cat.SetVfoAFrequencyAsync(hz).ConfigureAwait(false);
                int raw = await cat.GetSMeterAsync().ConfigureAwait(false);
                bool busy = await cat.GetBusyAsync().ConfigureAwait(false);
                result.Add(new Channel(hz, raw, busy));
            }
            return result;
        }

        public static async Task RunAsync(ICatInterface cat, long lowHz, long highHz, long stepHz)
        {
            long restore = await cat.GetVfoAFrequencyAsync().ConfigureAwait(false);

            while (true)
            {
                Ui.SafeClear();
                Ui.Title($"Band Scanner   -   {lowHz / 1e6:F3} to {highHz / 1e6:F3} MHz, {stepHz / 1000} kHz steps");
                Ui.WriteAt(2, 4, "Scanning...", ConsoleColor.DarkGray);

                List<Channel> chans = await SweepAsync(cat, lowHz, highHz, stepHz).ConfigureAwait(false);

                // Band map: one coloured cell per channel.
                int mapY = 5;
                Ui.WriteAt(2, mapY - 1, "Band map (cold->hot):", ConsoleColor.DarkGray);
                for (int i = 0; i < chans.Count && 2 + i < Ui.Width - 2; i++)
                    Ui.Cell(2 + i, mapY, Ui.HeatColor(chans[i].Raw / 255.0));

                // Busy list.
                int busyCount = 0;
                int row = mapY + 2;
                Ui.WriteAt(2, row++, "Active channels:", ConsoleColor.White);
                foreach (Channel c in chans)
                {
                    if (!c.Busy) continue;
                    busyCount++;
                    if (row < Ui.Height - 3)
                    {
                        Ui.WriteAt(4, row, $"{c.Hz / 1e6,9:F4} MHz  {Ui.Bar(c.Raw, 255, 20)} {Ui.SUnit(c.Raw)}",
                                   Ui.HeatColor(c.Raw / 255.0));
                        row++;
                    }
                }
                if (busyCount == 0) Ui.WriteAt(4, row, "(band is quiet  -  all channels clear)", ConsoleColor.DarkGray);

                Ui.WriteAt(2, Ui.Height - 2,
                    $"{busyCount} active / {chans.Count - busyCount} clear of {chans.Count}    R rescan   Esc back",
                    ConsoleColor.DarkGray);

                ConsoleKeyInfo k = Console.ReadKey(true);
                if (k.Key == ConsoleKey.Escape) break;
            }

            await cat.SetVfoAFrequencyAsync(restore).ConfigureAwait(false);
        }
    }
}
