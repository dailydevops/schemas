namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>A rule context of the <c>stx</c> binding.</summary>
internal sealed class StxCompiledPattern : CompiledPattern
{
    private const QueryNodeKinds Streamed =
        QueryNodeKinds.Element
        | QueryNodeKinds.Attribute
        | QueryNodeKinds.Text
        | QueryNodeKinds.Comment
        | QueryNodeKinds.ProcessingInstruction;

    internal StxCompiledPattern(StxPattern pattern)
        : base(Streamed, [])
    {
        ArgumentNullException.ThrowIfNull(pattern);
        Pattern = pattern;
    }

    /// <summary>Gets the pattern.</summary>
    internal StxPattern Pattern { get; }
}
