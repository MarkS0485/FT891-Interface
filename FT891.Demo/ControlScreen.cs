using System;
using System.Threading.Tasks;
using FT891.Core;

namespace FT891.Demo
{
    /// <summary>
    /// A live front panel for the virtual radio. Every key drives the real
    /// <see cref="ICatInterface"/>  -  tuning, mode, power, band  -  and the readouts
    /// (frequency, mode, power, a live S-meter) are read straight back over CAT.
    /// </summary>
    internal static class ControlScreen
    {
        private static readonly OperatingMode[] ModeCycle =
        {
            OperatingMode.LSB, OperatingMode.USB, OperatingMode.CW,
            OperatingMode.DATA_USB, OperatingMode.AM, OperatingMode.FM,
        };

        public static async Task RunAsync(ICatInterface cat)
        {
            Ui.SafeClear();
            Ui.Title("Radio Control   -   live front panel");
            DrawStaticLabels();

            while (true)
            {
                await DrawDynamicAsync(cat).ConfigureAwait(false);

                // Poll for a key for ~200 ms, otherwise loop to refresh the S-meter.
                ConsoleKeyInfo? key = null;
                for (int i = 0; i < 8 && key == null; i++)
                {
                    if (Console.KeyAvailable) key = Console.ReadKey(true);
                    else await Task.Delay(25).ConfigureAwait(false);
                }
                if (key == null) continue;

                long fa = await cat.GetVfoAFrequencyAsync().ConfigureAwait(false);
                switch (key.Value.Key)
                {
                    case ConsoleKey.Escape: return;
                    case ConsoleKey.RightArrow: await cat.SetVfoAFrequencyAsync(fa + 1_000).ConfigureAwait(false); break;
                    case ConsoleKey.LeftArrow:  await cat.SetVfoAFrequencyAsync(Math.Max(0, fa - 1_000)).ConfigureAwait(false); break;
                    case ConsoleKey.UpArrow:    await cat.SetVfoAFrequencyAsync(fa + 10_000).ConfigureAwait(false); break;
                    case ConsoleKey.DownArrow:  await cat.SetVfoAFrequencyAsync(Math.Max(0, fa - 10_000)).ConfigureAwait(false); break;
                    case ConsoleKey.PageUp:     await cat.BandUpAsync().ConfigureAwait(false); break;
                    case ConsoleKey.PageDown:   await cat.BandDownAsync().ConfigureAwait(false); break;
                    case ConsoleKey.M:          await CycleModeAsync(cat).ConfigureAwait(false); break;
                    case ConsoleKey.Oem6:       // ']'  power up
                        await cat.SetTxPowerAsync(await cat.GetTxPowerAsync().ConfigureAwait(false) + 5).ConfigureAwait(false); break;
                    case ConsoleKey.Oem4:       // '['  power down
                        await cat.SetTxPowerAsync(await cat.GetTxPowerAsync().ConfigureAwait(false) - 5).ConfigureAwait(false); break;
                }
            }
        }

        private static async Task CycleModeAsync(ICatInterface cat)
        {
            var cur = await cat.GetModeAsync().ConfigureAwait(false);
            int idx = Array.IndexOf(ModeCycle, cur);
            await cat.SetModeAsync(ModeCycle[(idx + 1) % ModeCycle.Length]).ConfigureAwait(false);
        }

        private static void DrawStaticLabels()
        {
            Ui.WriteAt(2, 4, "VFO-A", ConsoleColor.DarkGray);
            Ui.WriteAt(2, 7, "VFO-B", ConsoleColor.DarkGray);
            Ui.WriteAt(2, 9, "Mode", ConsoleColor.DarkGray);
            Ui.WriteAt(20, 9, "Power", ConsoleColor.DarkGray);
            Ui.WriteAt(2, 11, "S", ConsoleColor.DarkGray);

            Ui.WriteAt(2, Ui.Height - 2,
                "<-/-> 1kHz   ^/v 10kHz   PgUp/PgDn band   M mode   [ / ] power   Esc back",
                ConsoleColor.DarkGray);
        }

        private static async Task DrawDynamicAsync(ICatInterface cat)
        {
            long fa = await cat.GetVfoAFrequencyAsync().ConfigureAwait(false);
            long fb = await cat.GetVfoBFrequencyAsync().ConfigureAwait(false);
            var mode = await cat.GetModeAsync().ConfigureAwait(false);
            int pwr = await cat.GetTxPowerAsync().ConfigureAwait(false);
            int sm = await cat.GetSMeterAsync().ConfigureAwait(false);

            Ui.WriteAt(10, 5, $"{fa / 1_000_000.0,11:F4} MHz   ", ConsoleColor.Green);
            Ui.WriteAt(10, 7, $"{fb / 1_000_000.0,11:F4} MHz   ", ConsoleColor.DarkGreen);
            Ui.WriteAt(10, 9, $"{mode,-10}", ConsoleColor.Cyan);
            Ui.WriteAt(28, 9, $"{pwr,3} W ", ConsoleColor.Cyan);

            double frac = sm / 255.0;
            Ui.WriteAt(10, 11, Ui.Bar(sm, 255, 30), Ui.HeatColor(frac));
            Ui.WriteAt(44, 11, $"{Ui.SUnit(sm),-7} ({sm,3})  ", ConsoleColor.Yellow);
        }
    }
}
