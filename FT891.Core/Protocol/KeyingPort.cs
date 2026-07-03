using System;
using System.IO.Ports;

namespace FT891.Core
{
    /// <summary>
    /// Drives the FT-891's <b>second</b> USB COM port  -  the one that does NOT
    /// carry CAT. The radio's CP2105 USB bridge exposes two virtual serial
    /// ports: one carries the CAT protocol (use <see cref="FT891Cat"/>), the
    /// other exposes hardware keying lines  -  <b>RTS = PTT</b>,
    /// <b>DTR = CW/FSK key</b>, per Yaesu convention. No data flows on this
    /// port; only the control lines matter.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Hardware-only.</b> The simulator cannot model serial control lines,
    /// so this class is only meaningful against a real radio  -  and the radio's
    /// menus must be configured to take PTT/keying from the corresponding
    /// source (e.g. PTT SELECT = RTS).
    /// </para>
    /// <para>
    /// <b>TX safety.</b> <see cref="Close"/> and <see cref="Dispose"/> drop
    /// both lines (PTT off, key up) before closing the port, so an exiting
    /// app never leaves the rig keyed.
    /// </para>
    /// </remarks>
    public sealed class KeyingPort : IDisposable
    {
        private readonly SerialPort _port;

        /// <summary>Creates a keying port on the given COM port (not opened yet).</summary>
        /// <param name="portName">The second (non-CAT) COM port, e.g. <c>"COM4"</c>. Must not be null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="portName"/> is null.</exception>
        public KeyingPort(string portName)
        {
            if (portName == null) throw new ArgumentNullException(nameof(portName));
            // Baud rate is irrelevant  -  no data is exchanged; only RTS/DTR are used.
            _port = new SerialPort(portName, 9600);
        }

        /// <summary>True while the port is open.</summary>
        public bool IsOpen => _port.IsOpen;

        /// <summary>Opens the port with both lines dropped (PTT off, key up).</summary>
        /// <exception cref="FT891Exception">The port could not be opened
        /// (the original error is in <see cref="Exception.InnerException"/>).</exception>
        public void Open()
        {
            if (_port.IsOpen) return;
            try
            {
                _port.Open();
                _port.RtsEnable = false;
                _port.DtrEnable = false;
            }
            catch (Exception ex)
            {
                throw FT891Exception.ConnectFailed(ex);
            }
        }

        /// <summary>
        /// Drops both lines (PTT off, key up), then closes the port. Never
        /// throws; safe to call when already closed.
        /// </summary>
        public void Close()
        {
            try
            {
                if (_port.IsOpen)
                {
                    _port.RtsEnable = false;   // PTT off BEFORE the port goes away
                    _port.DtrEnable = false;   // key up
                    _port.Close();
                }
            }
            catch { /* never throws  -  TX safety is best-effort on teardown */ }
        }

        /// <summary>Drops both lines and releases the port. Never throws; safe
        /// to call more than once.</summary>
        public void Dispose()
        {
            Close();
            try { _port.Dispose(); } catch { /* Dispose must not throw */ }
        }

        /// <summary>
        /// Push-to-talk, driven by the RTS line. True keys the transmitter
        /// (when the radio is configured for RTS PTT). Reads false while the
        /// port is closed; setting while closed throws.
        /// </summary>
        /// <exception cref="FT891Exception">Set while the port is not open.</exception>
        public bool Ptt
        {
            get => _port.IsOpen && _port.RtsEnable;
            set
            {
                ThrowIfClosed();
                _port.RtsEnable = value;
            }
        }

        /// <summary>
        /// The CW/FSK keying line, driven by DTR. True is key-down (when the
        /// radio is configured for DTR keying). Reads false while the port is
        /// closed; setting while closed throws.
        /// </summary>
        /// <exception cref="FT891Exception">Set while the port is not open.</exception>
        public bool Key
        {
            get => _port.IsOpen && _port.DtrEnable;
            set
            {
                ThrowIfClosed();
                _port.DtrEnable = value;
            }
        }

        private void ThrowIfClosed()
        {
            if (!_port.IsOpen)
                throw new FT891Exception(
                    "The keying port is not open. Call Open() before setting PTT/Key.");
        }
    }
}
