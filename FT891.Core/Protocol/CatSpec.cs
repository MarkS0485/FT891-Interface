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
    //  Lengths are derived from (and kept consistent with) the exact frame
    //  formats produced/parsed by FT891Cat, so a count-driven read always
    //  lines up with the bytes a real radio (or the simulator) emits.
    // -----------------------------------------------------------------
    /// <summary>
    /// The CAT response-length table — the only place that encodes
    /// per-command knowledge. The engine uses it to know exactly how many
    /// bytes to read back for each command.
    /// </summary>
    public static class CatSpec
    {
        /// <summary>
        /// Maps each 2-character command key (case-insensitive) to the total
        /// number of bytes its read response occupies, including the 2-char
        /// prefix and the trailing semicolon — e.g. <c>"FA014250000;"</c>
        /// is 12 bytes. Commands not in the table produce no response.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> ResponseLength =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "FA", 12 }, { "FB", 12 },          // "FA" + 9-digit frequency + ";"
            { "MD",  5 },                         // "MD0" + 1 hex mode digit + ";"
            { "MC",  6 },                         // "MC" + 3-digit channel + ";"
            { "MR", 28 },                         // full memory block (read only)
            { "PC",  6 }, { "AG",  7 },
            { "RG",  7 }, { "MG",  6 },
            { "ML",  6 }, { "SQ",  7 },
            { "RA",  5 }, { "PA",  5 },
            { "AC",  7 },
            { "GT",  5 }, { "NR",  5 },
            { "RL",  6 }, { "NB",  5 },
            { "NL",  7 }, { "BC",  5 },
            { "BP",  9 }, { "IS", 10 },
            { "SH",  6 }, { "CO", 13 },
            { "KS",  6 }, { "KP",  5 },
            { "BI",  4 }, { "SD",  7 },
            { "CS",  4 }, { "KR",  4 },
            { "KM", 54 },
            { "VX",  4 }, { "VG",  6 }, { "VD",  7 },
            { "PR",  5 }, { "PL",  9 },
            { "CF", 10 },
            { "CT",  5 }, { "CN",  6 }, { "OS", 12 },
            { "SC",  4 },
            { "SM",  8 }, { "RM",  7 },
            { "BY",  4 }, { "IF", 34 },
            { "ID",  7 }, { "OI", 30 }, { "RS",  4 },
            { "DA",  5 }, { "LK",  4 }, { "FS",  4 },
            { "TS",  8 }, { "MS",  4 },
            { "AI",  4 }, { "UL",  4 },
            { "ST",  4 }, { "PS",  4 },
            { "NA",  5 },
        };
    }
}
