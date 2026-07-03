using System;
using System.Runtime.Serialization;

namespace FT891.Core
{
    /// <summary>
    /// The single exception type thrown by FT891.Core. Every runtime failure
    /// that escapes the library's public API  -  a connection that cannot be
    /// opened, a radio that does not respond, a transport fault mid-command,
    /// or a reply that cannot be parsed  -  surfaces as this one type, so a
    /// single <c>catch (FT891Exception)</c> handles them all.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The original error (e.g. <see cref="TimeoutException"/>,
    /// <see cref="System.IO.IOException"/>, <see cref="FormatException"/>)
    /// is preserved in <see cref="Exception.InnerException"/>, and
    /// <see cref="Exception.Message"/> describes what the library was doing
    /// when it failed  -  including the CAT command involved and, for parse
    /// failures, the raw response received.
    /// </para>
    /// <para>
    /// Argument-validation errors (developer misuse, e.g. passing
    /// <see langword="null"/> where a value is required) are deliberately
    /// <b>not</b> wrapped  -  they throw the standard
    /// <see cref="ArgumentNullException"/> / <see cref="ArgumentException"/>
    /// family, because they indicate a bug in the calling code rather than a
    /// runtime condition worth handling.
    /// </para>
    /// </remarks>
    [Serializable]
    public class FT891Exception : Exception
    {
        /// <summary>Initializes a new instance with a default message.</summary>
        public FT891Exception() { }

        /// <summary>Initializes a new instance with the given message.</summary>
        /// <param name="message">A description of the failure.</param>
        public FT891Exception(string message) : base(message) { }

        /// <summary>
        /// Initializes a new instance with the given message and the original
        /// exception that caused the failure.
        /// </summary>
        /// <param name="message">A description of the failure.</param>
        /// <param name="innerException">The underlying cause.</param>
        public FT891Exception(string message, Exception innerException)
            : base(message, innerException) { }

        /// <summary>Deserialization constructor.</summary>
        /// <param name="info">The serialized object data.</param>
        /// <param name="context">The contextual deserialization information.</param>
        protected FT891Exception(SerializationInfo info, StreamingContext context)
            : base(info, context) { }

        // -------------------------------------------------------------
        //  Factory helpers  -  the single place each failure category's
        //  message wording lives, so call sites stay one-liners.
        // -------------------------------------------------------------

        /// <summary>The radio never produced a ';'-terminated reply within the timeout.</summary>
        internal static FT891Exception Timeout(string command, int got, int expected, Exception inner,
                                               int attempts = 1)
            => new FT891Exception(
                $"Radio did not respond to '{command}' (" +
                (got > 0 ? $"{got} byte(s) received, no ';' terminator  -  expected a {expected}-byte reply"
                         : "no reply") + ")" +
                (attempts > 1 ? $" after {attempts} attempts" : "") + ". " +
                "Check the radio is on and the cable/port settings are correct.", inner);

        /// <summary>The radio answered <c>?;</c>  -  it rejected the command.</summary>
        internal static FT891Exception Rejected(string command, int attempts = 1)
            => new FT891Exception(
                $"Radio rejected '{command}' (replied \"?;\")" +
                (attempts > 1 ? $" after {attempts} attempts" : "") + ". " +
                "The command is unsupported, malformed, or refused in the radio's current state.");

        /// <summary>A command was attempted before the connection was opened.</summary>
        internal static FT891Exception NotConnected(string command)
            => new FT891Exception(
                $"Not connected to the radio (command '{command}'). Call Connect() first.");

        /// <summary>The serial port or TCP socket could not be opened.</summary>
        internal static FT891Exception ConnectFailed(Exception inner)
            => new FT891Exception(
                $"Could not open the radio connection: {inner.Message}", inner);

        /// <summary>The radio replied, but the response could not be parsed.</summary>
        internal static FT891Exception Malformed(string command, string raw, Exception inner)
            => new FT891Exception(
                $"Malformed response to '{command}': could not parse \"{raw}\".", inner);

        /// <summary>A transport-level fault occurred mid-command (not a timeout).</summary>
        internal static FT891Exception Transport(string command, Exception inner)
            => new FT891Exception(
                $"Transport error while executing '{command}': {inner.Message}", inner);
    }
}
