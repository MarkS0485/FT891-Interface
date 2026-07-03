using System;
using System.Collections.Generic;

namespace FT891.Core
{
    // -----------------------------------------------------------------
    //  Response-length table
    //
    //  This is the ONLY place that encodes per-command knowledge.
    //  Every entry is:  2-char command key  ->  total bytes returned
    //  including the 2-char prefix and the trailing semicolon.
    //
    //  e.g. "FA014250000;"  = 2 + 9 + 1 = 12 bytes
    //
    //  Lengths come from the official Yaesu "FT-891 CAT Operation
    //  Reference Book" (1909-C), cross-checked against Hamlib's
    //  rigs/yaesu/newcat.c + ft891.c. The engine reads replies up to the
    //  ';' terminator, so these values serve two purposes only: presence
    //  in the table marks a command as one that REPLIES (absent = set-only,
    //  nothing to read), and the value documents the expected frame size
    //  for error messages. KM is variable-length (up to 50 message chars);
    //  its entry is the maximum.
    // -----------------------------------------------------------------
    /// <summary>
    /// The CAT response-length table  -  the only place that encodes
    /// per-command knowledge. Presence of a command key marks it as one
    /// that produces a reply (the engine reads to the <c>';'</c>
    /// terminator); the value is the documented frame length per the
    /// Yaesu FT-891 CAT Reference Book (1909-C), used in error messages.
    /// </summary>
    public static class CatSpec
    {
        /// <summary>
        /// Maps each 2-character command key (case-insensitive) to the total
        /// number of bytes its read response occupies, including the 2-char
        /// prefix and the trailing semicolon  -  e.g. <c>"FA014250000;"</c>
        /// is 12 bytes. Commands not in the table produce no response.
        /// <c>KM</c> is variable-length; its entry is the maximum.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> ResponseLength =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "FA", 12 }, { "FB", 12 },          // "FA" + 9-digit frequency + ";"
            { "MD",  5 },                         // "MD0" + 1 hex mode digit + ";"
            { "MC",  6 },                         // "MC" + 3-digit channel + ";"
            { "MR", 28 },                         // memory block  -  same grid as IF
            { "MT", 41 },                         // memory block + tag flag + 12-char tag
            { "PC",  6 }, { "AG",  7 },
            { "RG",  7 }, { "MG",  6 },
            { "ML",  7 },                         // "ML" + P1 (0 on/off, 1 level) + 3 digits + ";"
            { "SQ",  7 },
            { "RA",  5 }, { "PA",  5 },
            { "AC",  6 },                         // "AC" + 3 digits + ";"
            { "GT",  5 }, { "NR",  5 },
            { "RL",  6 }, { "NB",  5 },
            { "NL",  7 }, { "BC",  5 },
            { "BP",  8 },                         // "BP0" + P2 (0 on/off, 1 freq) + 3 digits + ";"
            { "IS", 10 },                         // "IS0" + on flag + sign + 4 digits + ";"
            { "SH",  7 },                         // "SH0" + on flag + 2-digit width + ";"
            { "CO",  9 },                         // "CO0" + P2 selector + 4 digits + ";"
            { "KS",  6 }, { "KP",  5 },
            { "BI",  4 }, { "SD",  7 },
            { "CS",  4 }, { "KR",  4 },
            { "KM", 54 },                         // variable: "KM" + slot + up to 50 chars + ";"
            { "VX",  4 }, { "VG",  6 }, { "VD",  7 },
            { "PR",  5 }, { "PL",  6 },           // PL carries ONE 3-digit level
            { "CT",  5 }, { "CN",  8 },           // "CN00" + 3-digit tone index + ";"
            { "OS",  5 },                         // "OS0" + shift direction digit + ";"
            { "SC",  4 },
            { "SM",  7 }, { "RM",  7 },           // 3-digit meter values
            { "BY",  5 }, { "IF", 28 },
            { "ID",  7 }, { "OI", 28 }, { "RS",  4 },
            { "RI",  5 },                         // radio information flags
            { "TX",  4 }, { "MX",  4 },           // TX/MOX state reads
            { "RT",  4 }, { "XT",  4 },           // RX / TX clarifier on/off reads
            { "DA", 11 },                         // four 2-digit display fields
            { "LK",  4 }, { "FS",  4 },
            { "TS",  4 },                         // TXW on/off  -  NOT a TX-set command
            { "MS",  4 },
            { "AI",  4 }, { "UL",  4 },
            { "ST",  4 }, { "PS",  4 },
            { "NA",  5 },
            { "EX", 24 },                         // menu reads  -  variable; value is a nominal max
        };
    }
}
