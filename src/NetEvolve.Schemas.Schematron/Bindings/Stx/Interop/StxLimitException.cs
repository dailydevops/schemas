namespace NetEvolve.Schemas.Schematron.Bindings.Stx.Interop;

using System;

/// <summary>A reader limit (element depth, attributes of an element) that the instance exceeds; caught by <see cref="StxInstanceStream"/>.</summary>
#pragma warning disable CA1032, CA1064, RCS1194 // Internal control-flow exception that never leaves the stx run.
internal sealed class StxLimitException : Exception
{
    internal StxLimitException(DiagnosticCode code, string message, int line, int column)
        : base(message) => (Code, Line, Column) = (code, line, column);

    internal DiagnosticCode Code { get; }

    internal int Line { get; }

    internal int Column { get; }
}
#pragma warning restore CA1032, CA1064, RCS1194
