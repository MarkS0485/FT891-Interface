using System;
using System.Threading.Tasks;
using FT891.Core;
using FT891.Simulator;

namespace FT891.Demo
{
    /// <summary>
    /// A small, fun console playground for the FT-891 library. It spins up the
    /// virtual radio (FT891.Simulator) in-process, gives it a made-up band full of
    /// signals (<see cref="BandModel"/>), and drives it through the real CAT client
    /// (FT891.Core) — so the front panel, scanner and waterfall are all genuine
    /// library calls, no hardware required.
    ///
    /// Run with <c>--selftest</c> for a non-interactive smoke test of the whole loop.
    /// </summary>
    internal static class Program
    {
        // The toy band lives on 20 m; start tuned to a busy ragchew frequency.
        private const long StartHz = 14_250_000;
        private const long BandLowHz = 14_000_000;
        private const long BandHighHz = 14_350_000;
        private const long ScanStepHz = 5_000;

        private static async Task<int> Main(string[] args)
        {
            bool selfTest = Array.Exists(args, a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase));

            var band = new BandModel();
            var state = new RadioState { VfoAHz = StartHz, Mode = OperatingMode.USB };
            using (var server = new SimulatorServer(0, state, _ => { })
            {
                // The virtual radio's S-meter now follows the band model, animated over time.
                SignalSource = hz => band.StrengthAt(hz, Environment.TickCount / 120),
                BusyThreshold = 55,
            })
            {
                server.Start();
                using (var cat = new FT891Cat(new TcpCatTransport("127.0.0.1", server.Port, timeoutMs: 2000)))
                {
                    cat.Connect();
                    return selfTest ? await SelfTestAsync(cat, band).ConfigureAwait(false)
                                    : await RunInteractiveAsync(cat, band).ConfigureAwait(false);
                }
            }
        }

        private static async Task<int> RunInteractiveAsync(ICatInterface cat, BandModel band)
        {
            try { Console.CursorVisible = false; } catch { /* redirected */ }
            try
            {
                while (true)
                {
                    Ui.SafeClear();
                    Ui.Title("FT-891 Virtual Shack");

                    long fa = await cat.GetVfoAFrequencyAsync().ConfigureAwait(false);
                    var mode = await cat.GetModeAsync().ConfigureAwait(false);
                    int sm = await cat.GetSMeterAsync().ConfigureAwait(false);
                    Ui.WriteAt(2, 4, $"Tuned: {fa / 1e6:F4} MHz   {mode}   {Ui.SUnit(sm)}", ConsoleColor.Green);

                    Ui.WriteAt(2, 6, "1   Radio control      (tune, mode, power — live front panel)", ConsoleColor.White);
                    Ui.WriteAt(2, 7, "2   Band scanner       (sweep the band, find active channels)", ConsoleColor.White);
                    Ui.WriteAt(2, 8, "3   Listen + waterfall (live spectrum & scrolling waterfall)", ConsoleColor.White);
                    Ui.WriteAt(2, 10, "Q   Quit", ConsoleColor.DarkGray);
                    Ui.WriteAt(2, 12, "Driving a virtual FT-891 over CAT — everything here is a real library call.", ConsoleColor.DarkGray);

                    ConsoleKeyInfo k = Console.ReadKey(true);
                    switch (k.Key)
                    {
                        case ConsoleKey.D1: await ControlScreen.RunAsync(cat).ConfigureAwait(false); break;
                        case ConsoleKey.D2: await ScannerScreen.RunAsync(cat, BandLowHz, BandHighHz, ScanStepHz).ConfigureAwait(false); break;
                        case ConsoleKey.D3: await WaterfallScreen.RunAsync(cat, band).ConfigureAwait(false); break;
                        case ConsoleKey.Q:
                        case ConsoleKey.Escape:
                            Ui.SafeClear();
                            return 0;
                    }
                }
            }
            finally { try { Console.CursorVisible = true; } catch { } }
        }

        private static async Task<int> SelfTestAsync(ICatInterface cat, BandModel band)
        {
            Console.WriteLine("FT891.Demo self-test");
            Console.WriteLine("====================");

            Console.WriteLine($"Radio ID: {await cat.GetRadioIdAsync().ConfigureAwait(false)}");
            Console.WriteLine();

            Console.WriteLine("Band plan (made-up signals):");
            foreach (BandModel.Signal s in band.Signals)
                Console.WriteLine($"  {s.CenterHz / 1e6,9:F4} MHz  peak S{Math.Min(9, s.Peak / 21),-2} duty {s.Duty:P0}  {s.Label}");
            Console.WriteLine();

            Console.WriteLine($"Scanning {BandLowHz / 1e6:F3}–{BandHighHz / 1e6:F3} MHz in {ScanStepHz / 1000} kHz steps (via CAT)…");
            var chans = await ScannerScreen.SweepAsync(cat, BandLowHz, BandHighHz, ScanStepHz).ConfigureAwait(false);
            int busy = 0;
            foreach (Channel c in chans)
            {
                if (!c.Busy) continue;
                busy++;
                Console.WriteLine($"  ACTIVE {c.Hz / 1e6,9:F4} MHz  {Ui.SUnit(c.Raw)} ({c.Raw})");
            }
            Console.WriteLine($"  -> {busy} active / {chans.Count - busy} clear of {chans.Count} channels");
            Console.WriteLine();

            Console.WriteLine("Spectrum around 14.250 MHz (cold→hot: " + "' .:-=+*#%@'):");
            PrintSpectrum(band, 14_250_000, 24_000, 60);
            Console.WriteLine();
            Console.WriteLine("Waterfall (6 frames):");
            for (int t = 0; t < 6; t++) PrintSpectrum(band, 14_250_000, 24_000, 60, t);

            Console.WriteLine();
            Console.WriteLine("Self-test OK.");
            return 0;
        }

        private static void PrintSpectrum(BandModel band, long center, long span, int cols, int tick = 0)
        {
            var sb = new System.Text.StringBuilder(cols);
            for (int x = 0; x < cols; x++)
            {
                long hz = center - span / 2 + (long)((double)x * span / (cols - 1));
                sb.Append(Ui.HeatGlyph(band.StrengthAt(hz, tick) / 255.0));
            }
            Console.WriteLine("  " + sb);
        }
    }
}
