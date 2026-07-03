using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using FT891.Core;
using FT891.Simulator.Morse;

namespace FT891.Demo
{
    /// <summary>
    /// Listens to the CW beacon and decodes it live. It tunes to the beacon over
    /// CAT, then polls the S-meter as fast as it can  -  the meter rises and falls
    /// with the keying  -  and feeds that on/off stream to a <see cref="MorseDecoder"/>.
    ///
    /// The console is split down the middle: the right half shows the raw decode
    /// exactly as keyed (prosigns, abbreviations and all), the left half shows the
    /// same text with the CW shorthand expanded into plain English.
    /// </summary>
    internal static class MorseDecoderScreen
    {
        public static async Task RunAsync(ICatInterface cat, CwBeacon beacon)
        {
            await cat.SetVfoAFrequencyAsync(beacon.FrequencyHz).ConfigureAwait(false);
            await cat.SetModeAsync(OperatingMode.CW).ConfigureAwait(false);

            var dec = new MorseDecoder(MorseCode.UnitMs(beacon.Wpm));
            int threshold = Math.Max(40, beacon.PeakSmeter / 2);

            Ui.SafeClear();
            int midX = Ui.Width / 2;
            int top = 6;
            int colH = Math.Max(3, Ui.Height - top - 2);
            int leftW = midX - 3;
            int rightW = Ui.Width - midX - 3;

            DrawChrome(beacon, midX, top, colH);

            var render = Stopwatch.StartNew();
            bool keyDown = false;
            while (!Console.KeyAvailable)
            {
                int sm = await cat.GetSMeterAsync().ConfigureAwait(false);
                keyDown = sm > threshold;
                dec.Sample(keyDown, Environment.TickCount);

                if (render.ElapsedMilliseconds >= 100)
                {
                    render.Restart();
                    string text = dec.Text;
                    if (text.Length > 4000) text = text.Substring(text.Length - 4000);
                    string code = dec.Code;
                    if (code.Length > 8000) code = code.Substring(code.Length - 8000);
                    string readable = MorseAbbreviations.Expand(text);

                    Ui.WriteAt(2, 4, keyDown ? " KEY  " : " key  ", keyDown ? ConsoleColor.Yellow : ConsoleColor.DarkGray);

                    string[] left = WrapTail(readable, leftW, colH);
                    string[] right = WrapTail(code, rightW, colH);
                    for (int i = 0; i < colH; i++)
                    {
                        Ui.WriteAt(2, top + i, left[i].PadRight(leftW), ConsoleColor.Green);
                        Ui.WriteAt(midX + 2, top + i, right[i].PadRight(rightW), ConsoleColor.Gray);
                    }
                }
            }
            Console.ReadKey(true);
        }

        private static void DrawChrome(CwBeacon beacon, int midX, int top, int colH)
        {
            Ui.Title("Morse Decoder   -   listening to the CW beacon");
            Ui.WriteAt(12, 4, $"{beacon.FrequencyHz / 1e6:F4} MHz   {beacon.Wpm} WPM   (decoding the S-meter over CAT)",
                       ConsoleColor.DarkGray);

            Ui.WriteAt(2, 5, "READABLE  (shorthand expanded)", ConsoleColor.DarkGreen);
            Ui.WriteAt(midX + 2, 5, "RAW  (dits/dahs + letters)", ConsoleColor.DarkGray);
            for (int i = -1; i < colH; i++) Ui.WriteAt(midX, top + i, "", ConsoleColor.DarkCyan);

            Ui.WriteAt(2, Ui.Height - 1, "Esc back", ConsoleColor.DarkGray);
        }

        /// <summary>Word-wrap text to <paramref name="width"/> and return exactly the last <paramref name="height"/> lines.</summary>
        private static string[] WrapTail(string text, int width, int height)
        {
            var lines = new List<string>();
            string cur = "";
            foreach (string word in text.Split(' '))
            {
                if (word.Length == 0) continue;
                if (cur.Length == 0) cur = word;
                else if (cur.Length + 1 + word.Length <= width) cur += " " + word;
                else { lines.Add(cur); cur = word; }
                while (cur.Length > width) { lines.Add(cur.Substring(0, width)); cur = cur.Substring(width); }
            }
            if (cur.Length > 0) lines.Add(cur);

            var outp = new string[height];
            int start = Math.Max(0, lines.Count - height);
            for (int i = 0; i < height; i++)
                outp[i] = (start + i < lines.Count) ? lines[start + i] : "";
            return outp;
        }
    }
}
