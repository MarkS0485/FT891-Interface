using System;
using System.IO;
using System.Threading.Tasks;
using FT891.Core;
using FT891.Simulator;
using FT891.Simulator.Morse;

namespace FT891.Demo
{
    /// <summary>
    /// A small, fun console playground for the FT-891 library. It spins up the
    /// virtual radio (FT891.Simulator) in-process, gives it a made-up band full of
    /// signals (<see cref="BandModel"/>), and drives it through the real CAT client
    /// (FT891.Core)  -  so the front panel, scanner and waterfall are all genuine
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

        // The CW beacon lives in the CW portion of 20 m.
        private const long BeaconHz = 14_058_000;
        private const int BeaconWpm = 16;

        // Default CW source (an excerpt of the Clarke & Dawe script, with a CW
        // sign-off so the shorthand-expansion pane has something to chew on).
        // Override with:  --cw-source "path\to\file"
        private const string DefaultCwSource =
            "CQ CQ DE NESO = THE LIGHTS WENT OUT = AN UNSCHEDULED DEMAND SIDE RECONNECTION EVENT = " +
            "FOR ELEVEN HOURS = WE WORKED QUITE HARD ON THE WORDING = WE HAD EXCELLENT DOCUMENTATION = " +
            "THE PHYSICS EXPRESSED A DIVERGENT VIEW = HW? = 73 ES GL DE NESO K";

        private static async Task<int> Main(string[] args)
        {
            bool selfTest = Array.Exists(args, a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase));

            var band = new BandModel();
            var beacon = new CwBeacon(BeaconHz, LoadCwSource(args), BeaconWpm);
            var state = new RadioState { VfoAHz = StartHz, Mode = OperatingMode.USB };
            using (var server = new SimulatorServer(0, state, _ => { })
            {
                // The S-meter follows the band model (animated over time) with the CW
                // beacon overlaid  -  so tuning to the beacon yields decodable keying.
                SignalSource = hz => Math.Max(band.StrengthAt(hz, Environment.TickCount / 120),
                                              beacon.SignalAt(hz, Environment.TickCount)),
                BusyThreshold = 55,
            })
            {
                server.Start();
                using (var cat = new FT891Cat(new TcpCatTransport("127.0.0.1", server.Port, timeoutMs: 2000)))
                {
                    cat.Connect();
                    return selfTest ? await SelfTestAsync(cat, band, beacon).ConfigureAwait(false)
                                    : await RunInteractiveAsync(cat, band, beacon).ConfigureAwait(false);
                }
            }
        }

        private static string LoadCwSource(string[] args)
        {
            // 1) explicit --cw-source <path>
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], "--cw-source", StringComparison.OrdinalIgnoreCase))
                {
                    try { return File.ReadAllText(args[i + 1]); }
                    catch { /* fall through */ }
                }

            // 2) the bundled Clarke & Dawe script (embedded resource)
            try
            {
                var asm = typeof(Program).Assembly;
                string name = Array.Find(asm.GetManifestResourceNames(),
                    n => n.EndsWith("clarke_dawe_the_inertia_inquiry.md", StringComparison.OrdinalIgnoreCase));
                if (name != null)
                    using (var s = asm.GetManifestResourceStream(name))
                    using (var r = new StreamReader(s))
                        return r.ReadToEnd();
            }
            catch { /* fall through */ }

            // 3) last-ditch built-in line
            return DefaultCwSource;
        }

        private static async Task<int> RunInteractiveAsync(ICatInterface cat, BandModel band, CwBeacon beacon)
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

                    Ui.WriteAt(2, 6, "1   Radio control      (tune, mode, power  -  live front panel)", ConsoleColor.White);
                    Ui.WriteAt(2, 7, "2   Band scanner       (sweep the band, find active channels)", ConsoleColor.White);
                    Ui.WriteAt(2, 8, "3   Listen + waterfall (live spectrum & scrolling waterfall)", ConsoleColor.White);
                    Ui.WriteAt(2, 9, "4   Morse decoder      (decode the CW beacon: raw + plain English)", ConsoleColor.White);
                    Ui.WriteAt(2, 10, "5   Spectrum heatmap   (fast full-band CAT scan into a heatmap)", ConsoleColor.White);
                    Ui.WriteAt(2, 12, "Q   Quit", ConsoleColor.DarkGray);
                    Ui.WriteAt(2, 13, "Driving a virtual FT-891 over CAT  -  everything here is a real library call.", ConsoleColor.DarkGray);

                    ConsoleKeyInfo k = Console.ReadKey(true);
                    switch (k.Key)
                    {
                        case ConsoleKey.D1: await ControlScreen.RunAsync(cat).ConfigureAwait(false); break;
                        case ConsoleKey.D2: await ScannerScreen.RunAsync(cat, BandLowHz, BandHighHz, ScanStepHz).ConfigureAwait(false); break;
                        case ConsoleKey.D3: await WaterfallScreen.RunAsync(cat, band).ConfigureAwait(false); break;
                        case ConsoleKey.D4: await MorseDecoderScreen.RunAsync(cat, beacon).ConfigureAwait(false); break;
                        case ConsoleKey.D5: await HeatmapScreen.RunAsync(cat, BandLowHz, BandHighHz).ConfigureAwait(false); break;
                        case ConsoleKey.Q:
                        case ConsoleKey.Escape:
                            Ui.SafeClear();
                            return 0;
                    }
                }
            }
            finally { try { Console.CursorVisible = true; } catch { } }
        }

        private static async Task<int> SelfTestAsync(ICatInterface cat, BandModel band, CwBeacon beacon)
        {
            Console.WriteLine("FT891.Demo self-test");
            Console.WriteLine("====================");

            Console.WriteLine($"Radio ID: {await cat.GetRadioIdAsync().ConfigureAwait(false)}");
            Console.WriteLine();

            Console.WriteLine("Band plan (made-up signals):");
            foreach (BandModel.Signal s in band.Signals)
                Console.WriteLine($"  {s.CenterHz / 1e6,9:F4} MHz  peak S{Math.Min(9, s.Peak / 21),-2} duty {s.Duty:P0}  {s.Label}");
            Console.WriteLine();

            Console.WriteLine($"Scanning {BandLowHz / 1e6:F3}-{BandHighHz / 1e6:F3} MHz in {ScanStepHz / 1000} kHz steps (via CAT)...");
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

            Console.WriteLine("Spectrum around 14.250 MHz (cold->hot: " + "' .:-=+*#%@'):");
            PrintSpectrum(band, 14_250_000, 24_000, 60);
            Console.WriteLine();
            Console.WriteLine("Waterfall (6 frames):");
            for (int t = 0; t < 6; t++) PrintSpectrum(band, 14_250_000, 24_000, 60, t);
            Console.WriteLine();

            // ---- Morse: encode the beacon, decode it back, expand the shorthand ----
            Console.WriteLine($"CW beacon on {beacon.FrequencyHz / 1e6:F4} MHz at {beacon.Wpm} WPM.");
            string decoded = MorseDecoder.DecodeTimeline(
                MorseCode.ToKeyTimeline(beacon.SourceText, beacon.Wpm), MorseCode.UnitMs(beacon.Wpm));
            Console.WriteLine("  RAW MORSE  : " + Trunc(MorseOf("DE NESO ES 73 K", beacon.Wpm), 72));
            Console.WriteLine("  RAW decode : " + Trunc(decoded, 72));
            Console.WriteLine("  READABLE   : " + Trunc(MorseAbbreviations.Expand(decoded), 72));
            bool exact = decoded == beacon.SourceText;
            Console.WriteLine($"  Round-trip {(exact ? "matches" : "DIFFERS FROM")} the source text.");
            Console.WriteLine();

            Console.WriteLine("Self-test OK.");
            return exact ? 0 : 1;
        }

        private static string Trunc(string s, int max) => s.Length <= max ? s : s.Substring(0, max - 1) + "...";

        /// <summary>Decode <paramref name="text"/>'s own keyed timeline and return the raw dits/dahs view.</summary>
        private static string MorseOf(string text, int wpm)
        {
            double u = MorseCode.UnitMs(wpm);
            var dec = new MorseDecoder(u);
            long t = 0;
            foreach (KeySegment seg in MorseCode.ToKeyTimeline(MorseCode.Sanitize(text), wpm))
            {
                long end = t + seg.DurationMs;
                while (t < end) { dec.Sample(seg.KeyDown, t); t += (long)Math.Max(1, u / 8); }
            }
            for (int i = 0; i < 16; i++) { dec.Sample(false, t); t += (long)u; }
            dec.Flush();
            return dec.Code.Trim();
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
