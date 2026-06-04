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
    /// replies with a correctly formatted, byte-count-exact frame on a valid READ.
    /// Anything malformed is silently dropped (and logged with the reason).
    /// </summary>
    public sealed class SimulatorServer : IDisposable
    {
        // Read-only status/telemetry commands: they always answer from state and
        // never carry a SET payload.
        private static readonly HashSet<string> ReadOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MR", "IF", "OI", "ID", "SM", "RM", "BY", "RS", "TS", "MS", "UL", "NA"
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
        /// so a client can tune around and actually find signals — which is what the
        /// FT891.Demo scanner and waterfall use. Null (the default) keeps the plain
        /// static behaviour, so nothing else changes.
        /// </summary>
        public Func<long, int> SignalSource { get; set; }

        /// <summary>S-meter level (0..255) at or above which a channel reports busy (BY1;).</summary>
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
        /// valid READ, or <c>null</c> for a valid SET / dropped frame (no reply).
        /// </summary>
        private string ProcessFrame(string frame)
        {
            lock (_gate)
            {
                // --- validation: terminator ---
                if (frame.Length < 3 || frame[frame.Length - 1] != ';')
                {
                    _log($"[RX] {Show(frame)} -> REJECTED: missing terminator / too short");
                    return null;
                }

                // --- validation: 2-char alpha prefix ---
                string prefix = frame.Substring(0, 2).ToUpperInvariant();
                if (!char.IsLetter(prefix[0]) || !char.IsLetter(prefix[1]))
                {
                    _log($"[RX] {Show(frame)} -> REJECTED: non-alpha prefix");
                    return null;
                }

                // --- validation: prefix known to CatSpec ---
                if (!CatSpec.ResponseLength.TryGetValue(prefix, out int expectedLen))
                {
                    _log($"[RX] {Show(frame)} -> REJECTED: unknown command '{prefix}'");
                    return null;
                }

                // --- classify READ vs SET by byte count ---
                bool isSet;
                if (ReadOnly.Contains(prefix))
                {
                    isSet = false;
                }
                else if (prefix == "AC" && frame.Length == 6)
                {
                    isSet = true; // tuner set "AC00x;" is one byte shorter than its 7-byte reply
                }
                else if (frame.Length == expectedLen)
                {
                    isSet = true;
                }
                else if (frame.Length < expectedLen)
                {
                    isSet = false;
                }
                else
                {
                    _log($"[RX] {Show(frame)} -> REJECTED: byte count {frame.Length} exceeds {expectedLen} for '{prefix}'");
                    return null;
                }

                try
                {
                    if (isSet)
                    {
                        ApplySet(prefix, frame);
                        _log($"[RX] {Show(frame)} -> SET {prefix} accepted");
                        return null;
                    }

                    string response = BuildResponse(prefix, frame);
                    if (response.Length != expectedLen)
                    {
                        // Internal consistency guard — should never fire.
                        _log($"[RX] {Show(frame)} -> REJECTED: response length {response.Length} != {expectedLen}");
                        return null;
                    }
                    _log($"[RX] {Show(frame)} -> READ -> {response}");
                    return response;
                }
                catch (Exception ex)
                {
                    _log($"[RX] {Show(frame)} -> REJECTED: parse error ({ex.GetType().Name})");
                    return null;
                }
            }
        }

        private static string Show(string frame) => frame.Replace("\r", "\\r").Replace("\n", "\\n").PadRight(14);
        private static string B(bool b) => b ? "1" : "0";

        // ----------------------------------------------------------------
        //  READ:  format the answer out of RadioState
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
                case "MR": return $"MR{ChannelOf(request):D3}{s.VfoAHz:D9}0{(int)s.Mode:X1}00000000000;";
                case "PC": return $"PC{s.TxPower:D3};";
                case "AG": return $"AG0{s.AfGain:D3};";
                case "RG": return $"RG0{s.RfGain:D3};";
                case "MG": return $"MG{s.MicGain:D3};";
                case "ML": return $"ML{s.MonitorLevel:D3};";
                case "SQ": return $"SQ0{s.SqlLevel:D3};";
                case "RA": return $"RA{s.RfAttenuator:D2};";
                case "PA": return $"PA0{B(s.Preamp)};";
                case "AC": return $"AC00{(int)s.Tuner}0;";
                case "GT": return $"GT0{(int)s.Agc};";
                case "NR": return $"NR0{B(s.NoiseReduction)};";
                case "RL": return $"RL0{s.NoiseReductionLevel:D2};";
                case "NB": return $"NB0{B(s.NoiseBlanker)};";
                case "NL": return $"NL0{s.NoiseBlankerLevel:D3};";
                case "BC": return $"BC0{B(s.AutoNotch)};";
                case "BP": return $"BP0{B(s.ManualNotch)}{s.ManualNotchFreq:D4};";
                case "IS": return $"IS0{B(s.IfShiftOn)}{Sign(s.IfShift)}{Math.Abs(s.IfShift):D4};";
                case "SH": return $"SH0{s.Bandwidth:D2};";
                case "CO": return $"CO0{B(s.Contour)}{s.ContourLevel:D4}{s.ContourBias:D4};";
                case "KS": return $"KS{s.KeySpeed:D3};";
                case "KP": return $"KP{s.KeyPitch:D2};";
                case "BI": return $"BI{(int)s.BreakIn};";
                case "SD": return $"SD{s.SemiBreakInDelay:D4};";
                case "CS": return $"CS{B(s.CwSpot)};";
                case "KR": return $"KR{B(s.Keyer)};";
                case "KM": return $"KM{SlotOf(request)}{Slot(s, SlotOf(request)).PadRight(50).Substring(0, 50)};";
                case "VX": return $"VX{B(s.Vox)};";
                case "VG": return $"VG{s.VoxGain:D3};";
                case "VD": return $"VD{s.VoxDelay:D4};";
                case "PR": return $"PR0{B(s.SpeechProcessor)};";
                case "PL": return $"PL{s.SpeechInput:D3}{s.SpeechOutput:D3};";
                case "CF": return $"CF0{B(s.Clarifier)}{Sign(s.ClarifierOffset)}{Math.Abs(s.ClarifierOffset):D4};";
                case "CT": return $"CT0{B(s.Ctcss)};";
                case "CN": return $"CN0{s.CtcssNumber:D2};";
                case "OS": return $"OS{s.Offset:D9};";
                case "SC": return $"SC{(int)s.Scan};";
                case "SM": return $"SM0{Signal(s):D4};";
                case "RM": return $"RM{request[2]}{s.MeterValue:D3};";
                case "BY": return $"BY{B(SignalSource != null ? Signal(s) >= BusyThreshold : s.Busy)};";
                case "IF": return BuildIf(s);
                case "ID": return "ID0650;";
                case "OI": return BuildOi(s);
                case "DA": return $"DA0{s.Dimmer};";
                case "LK": return $"LK{B(s.Lock)};";
                case "FS": return $"FS{B(s.FastStep)};";
                case "AI": return $"AI{B(s.AutoInfo)};";
                case "ST": return $"ST{B(s.Split)};";
                case "PS": return $"PS{B(s.PowerOn)};";
                case "RS": return "RS0;";
                case "TS": return "TS00000;";
                case "MS": return "MS0;";
                case "UL": return "UL0;";
                case "NA": return "NA00;";
                default:
                    return s.Raw.TryGetValue(prefix, out string raw) ? raw : $"{prefix}0;";
            }
        }

        private int Signal(RadioState s)
            => SignalSource != null ? Math.Max(0, Math.Min(9999, SignalSource(s.VfoAHz))) : s.SMeterRaw;

        private static string Sign(int v) => v >= 0 ? "+" : "-";
        private static string Slot(RadioState s, int slot) => (slot >= 1 && slot <= 5) ? s.KeyerMemory[slot - 1] : "";
        private static int ChannelOf(string request) => request.Length >= 5 ? int.Parse(request.Substring(2, 3)) : 0;
        private static int SlotOf(string request) => request.Length >= 4 && char.IsDigit(request[2]) ? request[2] - '0' : 1;

        private static string BuildIf(RadioState s)
            => $"IF{s.VfoAHz:D9}000000{s.MemoryChannel:D3}0{(int)s.Mode:X1}000000{B(s.Transmitting)}000{B(s.Split)};";

        private static string BuildOi(RadioState s)
            => $"OI{s.VfoBHz:D9}0000000000{(int)s.Mode:X1}0000000;";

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
                case "ML": s.MonitorLevel = int.Parse(f.Substring(2, 3)); break;
                case "SQ": s.SqlLevel = int.Parse(f.Substring(3, 3)); break;
                case "RA": s.RfAttenuator = int.Parse(f.Substring(2, 2)); break;
                case "PA": s.Preamp = f[3] == '1'; break;
                case "AC": s.Tuner = (TunerState)int.Parse(f.Substring(4, 1)); break;
                case "GT": s.Agc = (AgcMode)int.Parse(f.Substring(3, 1)); break;
                case "NR": s.NoiseReduction = f[3] == '1'; break;
                case "RL": s.NoiseReductionLevel = int.Parse(f.Substring(3, 2)); break;
                case "NB": s.NoiseBlanker = f[3] == '1'; break;
                case "NL": s.NoiseBlankerLevel = int.Parse(f.Substring(3, 3)); break;
                case "BC": s.AutoNotch = f[3] == '1'; break;
                case "BP": s.ManualNotch = f[3] == '1'; s.ManualNotchFreq = int.Parse(f.Substring(4, 4)); break;
                case "IS": s.IfShiftOn = f[3] == '1'; s.IfShift = (f[4] == '-' ? -1 : 1) * int.Parse(f.Substring(5, 4)); break;
                case "SH": s.Bandwidth = int.Parse(f.Substring(3, 2)); break;
                case "CO": s.Contour = f[3] == '1'; s.ContourLevel = int.Parse(f.Substring(4, 4)); s.ContourBias = int.Parse(f.Substring(8, 4)); break;
                case "KS": s.KeySpeed = int.Parse(f.Substring(2, 3)); break;
                case "KP": s.KeyPitch = int.Parse(f.Substring(2, 2)); break;
                case "BI": s.BreakIn = (BreakInMode)int.Parse(f.Substring(2, 1)); break;
                case "SD": s.SemiBreakInDelay = int.Parse(f.Substring(2, 4)); break;
                case "CS": s.CwSpot = f[2] == '1'; break;
                case "KR": s.Keyer = f[2] == '1'; break;
                case "KM": SetKeyerMemory(s, f); break;
                case "VX": s.Vox = f[2] == '1'; break;
                case "VG": s.VoxGain = int.Parse(f.Substring(2, 3)); break;
                case "VD": s.VoxDelay = int.Parse(f.Substring(2, 4)); break;
                case "PR": s.SpeechProcessor = f[3] == '1'; break;
                case "PL": s.SpeechInput = int.Parse(f.Substring(2, 3)); s.SpeechOutput = int.Parse(f.Substring(5, 3)); break;
                case "CF": s.Clarifier = f[3] == '1'; s.ClarifierOffset = (f[4] == '-' ? -1 : 1) * int.Parse(f.Substring(5, 4)); break;
                case "CT": s.Ctcss = f[3] == '1'; break;
                case "CN": s.CtcssNumber = int.Parse(f.Substring(3, 2)); break;
                case "OS": s.Offset = int.Parse(f.Substring(2, 9)); break;
                case "SC": s.Scan = (ScanMode)int.Parse(f.Substring(2, 1)); break;
                case "DA": s.Dimmer = int.Parse(f.Substring(3, 1)); break;
                case "LK": s.Lock = f[2] == '1'; break;
                case "FS": s.FastStep = f[2] == '1'; break;
                case "AI": s.AutoInfo = f[2] == '1'; break;
                case "ST": s.Split = f[2] == '1'; break;
                case "PS": s.PowerOn = f[2] == '1'; break;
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
