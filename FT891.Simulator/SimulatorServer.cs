using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FT891.Core;

namespace FT891.Simulator
{
    /// <summary>
    /// A virtual FT-891 exposed over TCP (a stand-in for the radio's serial
    /// port). It reads ';'-terminated CAT frames, validates each one the way the
    /// real radio does, mutates <see cref="RadioState"/> on a valid SET, and
    /// replies with a frame formatted exactly per the Yaesu FT-891 CAT
    /// Reference Book (1909-C) on a valid READ. Rejected commands get the
    /// radio's real <c>?;</c> reply.
    /// </summary>
    public sealed class SimulatorServer : IDisposable
    {
        // The exact byte length of each command's READ query (prefix +
        // parameter selectors + ';'). A frame of exactly this length is a
        // READ; a longer frame is a SET.
        private static readonly Dictionary<string, int> ReadQueryLength =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            // "XX;" reads
            { "FA", 3 }, { "FB", 3 }, { "MC", 3 }, { "PC", 3 }, { "MG", 3 },
            { "KS", 3 }, { "KP", 3 }, { "BI", 3 }, { "SD", 3 }, { "CS", 3 },
            { "KR", 3 }, { "VX", 3 }, { "VG", 3 }, { "VD", 3 }, { "PL", 3 },
            { "SC", 3 }, { "BY", 3 }, { "IF", 3 }, { "ID", 3 }, { "OI", 3 },
            { "RS", 3 }, { "MS", 3 }, { "UL", 3 }, { "TS", 3 }, { "LK", 3 },
            { "FS", 3 }, { "AI", 3 }, { "ST", 3 }, { "PS", 3 }, { "DA", 3 },
            { "TX", 3 }, { "MX", 3 }, { "RT", 3 }, { "XT", 3 }, { "AC", 3 },
            { "NA", 3 }, { "RI", 3 },
            // "XXp;" reads  -  one selector digit
            { "MD", 4 }, { "AG", 4 }, { "RG", 4 }, { "SQ", 4 }, { "RA", 4 },
            { "PA", 4 }, { "GT", 4 }, { "NR", 4 }, { "RL", 4 }, { "NB", 4 },
            { "NL", 4 }, { "BC", 4 }, { "PR", 4 }, { "SM", 4 }, { "RM", 4 },
            { "KM", 4 }, { "SH", 4 }, { "IS", 4 }, { "OS", 4 }, { "ML", 4 },
            { "CT", 4 },
            // "XXpp;" reads  -  two selector digits
            { "BP", 5 }, { "CO", 5 }, { "CN", 5 },
            // "XXccc;" reads  -  channel number
            { "MR", 6 },
        };

        // Commands that only ever READ  -  a longer frame is invalid, never a SET.
        private static readonly HashSet<string> ReadOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MR", "IF", "OI", "ID", "SM", "RM", "BY", "RS", "TS", "MS", "UL", "NA", "RI"
        };

        // Commands that only ever SET  -  they have no read form and no reply.
        // The value is the exact frame length the radio accepts.
        private static readonly Dictionary<string, int> SetOnly =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "AB", 3 }, { "BA", 3 }, { "SV", 3 }, { "BU", 3 }, { "BD", 3 },
            { "UP", 3 }, { "DN", 3 }, { "ZI", 3 }, { "BS", 5 },
            { "AM", 3 }, { "MA", 3 }, { "CH", 4 }, { "QI", 3 }, { "QR", 3 },
            { "MW", 28 }, { "MT", 41 }, { "KY", 4 },
            { "RC", 3 }, { "RU", 7 }, { "RD", 7 }, { "PB", 5 }, { "LM", 5 }
        };

        private readonly RadioState     _state;
        private readonly Action<string> _log;
        private readonly object         _gate = new object();

        private TcpListener             _listener;
        private CancellationTokenSource _cts;

        public SimulatorServer(int port = 4000, RadioState state = null, Action<string> log = null)
        {
            RequestedPort = port;
            _state = state ?? new RadioState();
            _log   = log ?? Console.WriteLine;
        }

        public int RequestedPort { get; }

        /// <summary>The actual bound port (meaningful after <see cref="Start"/>; useful when port 0 was requested).</summary>
        public int Port { get; private set; }

        public RadioState State => _state;

        /// <summary>
        /// Optional virtual "band": given the tuned VFO-A frequency in Hz, return an
        /// S-meter reading (0..255). When set, SM and BY reads reflect it instead of
        /// the static <see cref="RadioState.SMeterRaw"/>/<see cref="RadioState.Busy"/>,
        /// so a client can tune around and actually find signals  -  which is what the
        /// FT891.Demo scanner and waterfall use. Null (the default) keeps the plain
        /// static behaviour, so nothing else changes.
        /// </summary>
        public Func<long, int> SignalSource { get; set; }

        /// <summary>S-meter level (0..255) at or above which a channel reports busy (BY1...).</summary>
        public int BusyThreshold { get; set; } = 64;

        public void Start()
        {
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Loopback, RequestedPort);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _log($"[SIM] FT-891 virtual radio listening on 127.0.0.1:{Port}");
            Task.Run(() => AcceptLoopAsync(_cts.Token));
        }

        public void Stop()
        {
            try { _cts?.Cancel(); } catch { /* ignore */ }
            try { _listener?.Stop(); } catch { /* ignore */ }
        }

        public void Dispose() => Stop();

        private async Task AcceptLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false); }
                catch { break; } // listener stopped
                _ = Task.Run(() => HandleClientAsync(client, token));
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken token)
        {
            using (client)
            using (var stream = client.GetStream())
            {
                client.NoDelay = true;
                var buffer = new byte[1024];
                var pending = new List<byte>();

                while (!token.IsCancellationRequested)
                {
                    int read;
                    try { read = await stream.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false); }
                    catch { break; }
                    if (read == 0) break; // peer closed

                    for (int i = 0; i < read; i++)
                        pending.Add(buffer[i]);

                    // Extract every complete ';'-terminated frame currently buffered.
                    int semi;
                    while ((semi = pending.IndexOf((byte)';')) >= 0)
                    {
                        string frame = Encoding.ASCII.GetString(pending.ToArray(), 0, semi + 1);
                        pending.RemoveRange(0, semi + 1);

                        string response = ProcessFrame(frame);
                        if (response != null)
                        {
                            byte[] outBytes = Encoding.ASCII.GetBytes(response);
                            await stream.WriteAsync(outBytes, 0, outBytes.Length, token).ConfigureAwait(false);
                            await stream.FlushAsync(token).ConfigureAwait(false);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Validate and act on a single frame. Returns the response string for a
        /// valid READ, <c>"?;"</c> for a rejected frame (exactly what the real
        /// radio replies), or <c>null</c> for an accepted SET (no reply).
        /// </summary>
        private string ProcessFrame(string frame)
        {
            lock (_gate)
            {
                // --- validation: terminator ---
                if (frame.Length < 3 || frame[frame.Length - 1] != ';')
                {
                    _log($"[RX] {Show(frame)} -> REJECTED: missing terminator / too short");
                    return "?;";
                }

                // --- validation: 2-char alpha prefix ---
                string prefix = frame.Substring(0, 2).ToUpperInvariant();
                if (!char.IsLetter(prefix[0]) || !char.IsLetter(prefix[1]))
                {
                    _log($"[RX] {Show(frame)} -> REJECTED: non-alpha prefix");
                    return "?;";
                }

                try
                {
                    // --- set-only commands: no read form, no reply ---
                    if (SetOnly.TryGetValue(prefix, out int setOnlyLen))
                    {
                        if (frame.Length != setOnlyLen)
                        {
                            _log($"[RX] {Show(frame)} -> REJECTED: bad length {frame.Length} for '{prefix}' (expects {setOnlyLen})");
                            return "?;";
                        }
                        ApplySet(prefix, frame);
                        _log($"[RX] {Show(frame)} -> SET {prefix} accepted");
                        return null;
                    }

                    // --- everything else must have a known read-query length ---
                    if (!ReadQueryLength.TryGetValue(prefix, out int queryLen))
                    {
                        _log($"[RX] {Show(frame)} -> REJECTED: unknown command '{prefix}'");
                        return "?;";
                    }

                    if (frame.Length == queryLen)
                    {
                        string response = BuildResponse(prefix, frame);
                        _log($"[RX] {Show(frame)} -> READ -> {response}");
                        return response;
                    }

                    if (frame.Length > queryLen && !ReadOnly.Contains(prefix))
                    {
                        // A SET frame mirrors the answer frame: same length per
                        // the 1909-C grids (KM is variable, up to 54).
                        bool lengthOk = prefix.Equals("KM", StringComparison.OrdinalIgnoreCase)
                            ? frame.Length <= CatSpec.ResponseLength["KM"]
                            : CatSpec.ResponseLength.TryGetValue(prefix, out int setLen) && frame.Length == setLen;
                        if (!lengthOk)
                        {
                            _log($"[RX] {Show(frame)} -> REJECTED: bad SET length {frame.Length} for '{prefix}'");
                            return "?;";
                        }
                        ApplySet(prefix, frame);
                        _log($"[RX] {Show(frame)} -> SET {prefix} accepted");
                        return null;
                    }

                    _log($"[RX] {Show(frame)} -> REJECTED: bad length {frame.Length} for '{prefix}'");
                    return "?;";
                }
                catch (Exception ex)
                {
                    _log($"[RX] {Show(frame)} -> REJECTED: parse error ({ex.GetType().Name})");
                    return "?;";
                }
            }
        }

        private static string Show(string frame) => frame.Replace("\r", "\\r").Replace("\n", "\\n").PadRight(14);
        private static string B(bool b) => b ? "1" : "0";

        // ----------------------------------------------------------------
        //  READ:  format the answer out of RadioState
        //  Every frame matches the Yaesu 1909-C answer grid exactly.
        // ----------------------------------------------------------------
        private string BuildResponse(string prefix, string request)
        {
            RadioState s = _state;
            switch (prefix)
            {
                case "FA": return $"FA{s.VfoAHz:D9};";
                case "FB": return $"FB{s.VfoBHz:D9};";
                case "MD": return $"MD0{(int)s.Mode:X1};";
                case "MC": return $"MC{s.MemoryChannel:D3};";
                case "MR": return StatusGrid("MR", ChannelOf(request), s.VfoAHz, s);
                case "PC": return $"PC{s.TxPower:D3};";
                case "AG": return $"AG0{s.AfGain:D3};";
                case "RG": return $"RG0{s.RfGain:D3};";
                case "MG": return $"MG{s.MicGain:D3};";
                case "ML": return request[2] == '1'
                                ? $"ML1{s.MonitorLevel:D3};"
                                : $"ML0{(s.MonitorOn ? 1 : 0):D3};";
                case "SQ": return $"SQ0{s.SqlLevel:D3};";
                case "RA": return $"RA0{B(s.Attenuator)};";
                case "PA": return $"PA0{B(s.Preamp)};";
                case "AC": return $"AC00{(int)s.Tuner};";
                case "GT": return $"GT0{(int)s.Agc};";
                case "NR": return $"NR0{B(s.NoiseReduction)};";
                case "RL": return $"RL0{s.NoiseReductionLevel:D2};";
                case "NB": return $"NB0{B(s.NoiseBlanker)};";
                case "NL": return $"NL0{s.NoiseBlankerLevel:D3};";
                case "BC": return $"BC0{B(s.AutoNotch)};";
                case "BP": return request[3] == '1'
                                ? $"BP01{s.ManualNotchFreq:D3};"
                                : $"BP00{(s.ManualNotch ? 1 : 0):D3};";
                case "IS": return $"IS0{B(s.IfShiftOn)}{Sign(s.IfShift)}{Math.Abs(s.IfShift):D4};";
                case "SH": return $"SH0{B(s.BandwidthOn)}{s.Bandwidth:D2};";
                case "CO": return request[3] == '1'
                                ? $"CO01{s.ContourFreq:D4};"
                                : $"CO00{(s.Contour ? 1 : 0):D4};";
                case "KS": return $"KS{s.KeySpeed:D3};";
                case "KP": return $"KP{s.KeyPitch:D2};";
                case "BI": return $"BI{(int)s.BreakIn};";
                case "SD": return $"SD{s.SemiBreakInDelay:D4};";
                case "CS": return $"CS{B(s.CwSpot)};";
                case "KR": return $"KR{B(s.Keyer)};";
                case "KM": return $"KM{SlotOf(request)}{Slot(s, SlotOf(request))};";   // variable length
                case "VX": return $"VX{B(s.Vox)};";
                case "VG": return $"VG{s.VoxGain:D3};";
                case "VD": return $"VD{s.VoxDelay:D4};";
                case "PR": return $"PR0{B(s.SpeechProcessor)};";
                case "PL": return $"PL{s.SpeechLevel:D3};";
                case "CT": return $"CT0{B(s.Ctcss)};";
                case "CN": return $"CN00{s.CtcssNumber:D3};";
                case "OS": return $"OS0{(int)s.Shift};";
                case "SC": return $"SC{(int)s.Scan};";
                case "SM": return $"SM0{Math.Min(Signal(s), 255):D3};";
                case "RM": return $"RM{request[2]}{s.MeterValue:D3};";
                case "BY": return $"BY{B(SignalSource != null ? Signal(s) >= BusyThreshold : s.Busy)}0;";
                case "IF": return StatusGrid("IF", s.MemoryChannel, s.VfoAHz, s);
                case "ID": return "ID0650;";
                case "OI": return StatusGrid("OI", s.MemoryChannel, s.VfoBHz, s);
                case "RI": return $"RI0{B(s.Transmitting)};";
                case "DA": return $"DA{s.LcdContrast:D2}{s.BacklightLevel:D2}{s.LcdLevel:D2}{s.TxBusyLevel:D2};";
                case "LK": return $"LK{B(s.Lock)};";
                case "FS": return $"FS{B(s.FastStep)};";
                case "AI": return $"AI{B(s.AutoInfo)};";
                case "ST": return $"ST{B(s.Split)};";
                case "PS": return $"PS{B(s.PowerOn)};";
                case "TX": return $"TX{(s.Transmitting ? (s.Mox ? 1 : 2) : 0)};";
                case "MX": return $"MX{B(s.Mox)};";
                case "RT": return $"RT{B(s.RxClarifier)};";
                case "XT": return $"XT{B(s.TxClarifier)};";
                case "RS": return "RS0;";
                case "TS": return "TS0;";
                case "MS": return "MS0;";
                case "UL": return "UL0;";
                case "NA": return "NA00;";
                default:
                    return s.Raw.TryGetValue(prefix, out string raw) ? raw : "?;";
            }
        }

        // The 28-byte consolidated status grid shared by IF, OI and MR:
        // ch(3) freq(9) clar-sign(1) clar(4) RX-clar(1) TX-clar(1) mode(1)
        // VFO/MEM(1) CTCSS(1) "00"(2) shift(1) ";"
        private static string StatusGrid(string prefix, int channel, long freqHz, RadioState s)
            => $"{prefix}{channel:D3}{freqHz:D9}{Sign(s.ClarifierOffset)}{Math.Abs(s.ClarifierOffset):D4}" +
               $"{B(s.RxClarifier)}{B(s.TxClarifier)}{(int)s.Mode:X1}0{B(s.Ctcss)}00{(int)s.Shift};";

        private int Signal(RadioState s)
            => SignalSource != null ? Math.Max(0, Math.Min(255, SignalSource(s.VfoAHz))) : s.SMeterRaw;

        private static string Sign(int v) => v >= 0 ? "+" : "-";
        private static string Slot(RadioState s, int slot) => (slot >= 1 && slot <= 5) ? s.KeyerMemory[slot - 1] : "";
        private static int ChannelOf(string request) => request.Length >= 5 ? int.Parse(request.Substring(2, 3)) : 0;
        private static int SlotOf(string request) => request.Length >= 4 && char.IsDigit(request[2]) ? request[2] - '0' : 1;

        // ----------------------------------------------------------------
        //  SET:  parse the payload into RadioState
        // ----------------------------------------------------------------
        private void ApplySet(string prefix, string f)
        {
            RadioState s = _state;
            switch (prefix)
            {
                case "FA": s.VfoAHz = long.Parse(f.Substring(2, 9)); break;
                case "FB": s.VfoBHz = long.Parse(f.Substring(2, 9)); break;
                case "MD": s.Mode = (OperatingMode)Convert.ToInt32(f.Substring(3, 1), 16); break;
                case "MC": s.MemoryChannel = int.Parse(f.Substring(2, 3)); break;
                case "PC": s.TxPower = int.Parse(f.Substring(2, 3)); break;
                case "AG": s.AfGain = int.Parse(f.Substring(3, 3)); break;
                case "RG": s.RfGain = int.Parse(f.Substring(3, 3)); break;
                case "MG": s.MicGain = int.Parse(f.Substring(2, 3)); break;
                case "ML":
                    if (f[2] == '1') s.MonitorLevel = int.Parse(f.Substring(3, 3));
                    else             s.MonitorOn = int.Parse(f.Substring(3, 3)) != 0;
                    break;
                case "SQ": s.SqlLevel = int.Parse(f.Substring(3, 3)); break;
                case "RA": s.Attenuator = f[3] == '1'; break;
                case "PA": s.Preamp = f[3] == '1'; break;
                case "AC": s.Tuner = (TunerState)int.Parse(f.Substring(4, 1)); break;
                case "GT": s.Agc = (AgcMode)int.Parse(f.Substring(3, 1)); break;
                case "NR": s.NoiseReduction = f[3] == '1'; break;
                case "RL": s.NoiseReductionLevel = int.Parse(f.Substring(3, 2)); break;
                case "NB": s.NoiseBlanker = f[3] == '1'; break;
                case "NL": s.NoiseBlankerLevel = int.Parse(f.Substring(3, 3)); break;
                case "BC": s.AutoNotch = f[3] == '1'; break;
                case "BP":
                    if (f[3] == '1') s.ManualNotchFreq = int.Parse(f.Substring(4, 3));
                    else             s.ManualNotch = int.Parse(f.Substring(4, 3)) != 0;
                    break;
                case "IS": s.IfShiftOn = f[3] == '1'; s.IfShift = (f[4] == '-' ? -1 : 1) * int.Parse(f.Substring(5, 4)); break;
                case "SH": s.BandwidthOn = f[3] == '1'; s.Bandwidth = int.Parse(f.Substring(4, 2)); break;
                case "CO":
                    if (f[3] == '1') s.ContourFreq = int.Parse(f.Substring(4, 4));
                    else             s.Contour = int.Parse(f.Substring(4, 4)) != 0;
                    break;
                case "KS": s.KeySpeed = int.Parse(f.Substring(2, 3)); break;
                case "KP": s.KeyPitch = int.Parse(f.Substring(2, 2)); break;
                case "BI": s.BreakIn = (BreakInMode)int.Parse(f.Substring(2, 1)); break;
                case "SD": s.SemiBreakInDelay = int.Parse(f.Substring(2, 4)); break;
                case "CS": s.CwSpot = f[2] == '1'; break;
                case "KR": s.Keyer = f[2] == '1'; break;
                case "KM": SetKeyerMemory(s, f); break;
                case "KY": break;                                  // keyer playback  -  nothing to model
                case "VX": s.Vox = f[2] == '1'; break;
                case "VG": s.VoxGain = int.Parse(f.Substring(2, 3)); break;
                case "VD": s.VoxDelay = int.Parse(f.Substring(2, 4)); break;
                case "PR": s.SpeechProcessor = f[3] == '1'; break;
                case "PL": s.SpeechLevel = int.Parse(f.Substring(2, 3)); break;
                case "CT": s.Ctcss = f[3] != '0'; break;           // CT01 = enc/dec, CT02 = enc
                case "CN": s.CtcssNumber = int.Parse(f.Substring(4, 3)); break;
                case "OS": s.Shift = (RepeaterShift)int.Parse(f.Substring(3, 1)); break;
                case "SC": s.Scan = (ScanMode)int.Parse(f.Substring(2, 1)); break;
                case "DA":
                    s.LcdContrast    = int.Parse(f.Substring(2, 2));
                    s.BacklightLevel = int.Parse(f.Substring(4, 2));
                    s.LcdLevel       = int.Parse(f.Substring(6, 2));
                    s.TxBusyLevel    = int.Parse(f.Substring(8, 2));
                    break;
                case "LK": s.Lock = f[2] == '1'; break;
                case "FS": s.FastStep = f[2] == '1'; break;
                case "AI": s.AutoInfo = f[2] == '1'; break;
                case "ST": s.Split = f[2] != '0'; break;
                case "PS": s.PowerOn = f[2] == '1'; break;
                case "TX": s.Transmitting = f[2] != '0'; break;
                case "MX": s.Mox = f[2] == '1'; s.Transmitting = s.Mox; break;
                case "RT": s.RxClarifier = f[2] == '1'; break;
                case "XT": s.TxClarifier = f[2] == '1'; break;
                case "RC": s.ClarifierOffset = 0; break;
                case "RU": s.ClarifierOffset += int.Parse(f.Substring(2, f.Length - 3)); break;
                case "RD": s.ClarifierOffset -= int.Parse(f.Substring(2, f.Length - 3)); break;
                case "AB": s.VfoBHz = s.VfoAHz; break;
                case "BA": s.VfoAHz = s.VfoBHz; break;
                case "SV": long t = s.VfoAHz; s.VfoAHz = s.VfoBHz; s.VfoBHz = t; break;
                case "UP": s.VfoAHz += 10; break;
                case "DN": s.VfoAHz -= 10; break;
                case "MW": case "MT": case "BS": case "BU": case "BD": case "ZI":
                case "AM": case "MA": case "CH": case "QI": case "QR":
                case "PB": case "LM":
                    break;                                         // accepted, not modelled
                default: s.Raw[prefix] = f; break;
            }
        }

        private static void SetKeyerMemory(RadioState s, string f)
        {
            int slot = f[2] - '0';
            if (slot >= 1 && slot <= 5)
                s.KeyerMemory[slot - 1] = f.Substring(3, f.Length - 4).Trim();
        }
    }
}
