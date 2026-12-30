namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>A grammar that is not valid Invisible XML; the message says why.</summary>
#pragma warning disable CA1032, CA1064, RCS1194 // Internal control-flow exception that never leaves the processor.
internal sealed class IxmlGrammarException : Exception
{
    internal IxmlGrammarException(string message, int position = -1)
        : base(message) => Position = position;

    /// <summary>Gets the zero-based offset into the grammar text, or -1.</summary>
    internal int Position { get; }
}
#pragma warning restore CA1032, CA1064, RCS1194
