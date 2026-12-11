namespace NetEvolve.Schemas.Schematron.Bindings.Stx.Interop;

/// <summary>The failure of reading an instance, filled in by <see cref="StxInstanceStream"/> when the stream ends early.</summary>
internal sealed class StxInstanceFailure
{
    /// <summary>The code of a limit, or <see langword="null"/> for a failure of the reader.</summary>
    internal DiagnosticCode? Code { get; set; }

    internal string? Message { get; set; }

    internal int Line { get; set; }

    internal int Column { get; set; }
}
