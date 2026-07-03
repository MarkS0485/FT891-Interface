using System;
using System.Collections.Generic;
using System.Text;

namespace FT891.Simulator.Morse
{
    /// <summary>
    /// Turns a raw CW decode into something a non-operator can read: expands the
    /// Q-codes, prosigns and operating abbreviations hams send in shorthand back
    /// into plain English, and lower-cases the rest. "CQ DE M0XYZ ES 73 K" becomes
    /// "calling any station, this is M0XYZ and best regards, over".
    /// </summary>
    public static class MorseAbbreviations
    {
        private static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // calling / control
            ["CQ"] = "calling any station", ["DE"] = "this is", ["K"] = "over",
            ["KN"] = "over to you only", ["AR"] = "end of message", ["SK"] = "end of contact",
            ["BT"] = " - ", ["R"] = "roger", ["AS"] = "wait",
            // Q-codes
            ["QTH"] = "location", ["QRZ"] = "who is calling me", ["QRM"] = "interference",
            ["QRN"] = "static", ["QSB"] = "signal is fading", ["QRP"] = "low power",
            ["QRO"] = "high power", ["QRT"] = "closing down", ["QSL"] = "confirmed",
            ["QSO"] = "contact", ["QRX"] = "stand by", ["QSY"] = "changing frequency",
            // common operating shorthand
            ["WX"] = "weather", ["HW"] = "how do you copy", ["HR"] = "here",
            ["TU"] = "thank you", ["TNX"] = "thanks", ["TKS"] = "thanks",
            ["UR"] = "your", ["U"] = "you", ["ES"] = "and", ["PSE"] = "please",
            ["OM"] = "old man", ["YL"] = "young lady", ["FB"] = "fine business",
            ["GM"] = "good morning", ["GA"] = "good afternoon", ["GE"] = "good evening",
            ["GL"] = "good luck", ["GUD"] = "good", ["CUL"] = "see you later",
            ["BCNU"] = "be seeing you", ["ABT"] = "about", ["B4"] = "before",
            ["WID"] = "with", ["WUD"] = "would", ["NR"] = "number", ["RST"] = "signal report",
            ["VY"] = "very", ["AGN"] = "again", ["ANT"] = "antenna", ["RIG"] = "radio",
            ["DX"] = "long distance", ["CFM"] = "confirm", ["DR"] = "dear",
            ["73"] = "best regards", ["88"] = "love and kisses", ["5NN"] = "599",
        };

        public static bool TryExpand(string token, out string expansion) => Map.TryGetValue(token, out expansion);

        /// <summary>Expand a raw decoded string into readable text.</summary>
        public static string Expand(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var sb = new StringBuilder(raw.Length + 16);
            foreach (string token in raw.Split(' '))
            {
                if (token.Length == 0) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Map.TryGetValue(token, out string e) ? e : token.ToLowerInvariant());
            }
            return sb.ToString();
        }
    }
}
