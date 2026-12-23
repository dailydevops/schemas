namespace NetEvolve.Schemas.XQuery.Construction.Core;

using System;

/// <summary>A type or dynamic error of node construction, or a breach of a limit of the construction.</summary>
#pragma warning disable CA1032, CA1064, RCS1194 // Internal exception of the evaluator that never leaves the engine.
internal sealed class XQueryConstructionException : Exception
{
    /// <summary>The code of a breach of the node count limit of the sink.</summary>
    internal const string NodeCountExceeded = "XQ0001";

    /// <summary>The code of an exhausted work budget; it is the code of the XPath engine for the same condition.</summary>
    internal const string WorkBudgetExceeded = "XP0010";

    internal XQueryConstructionException(string code, string message)
        : base(message) => Code = code;

    /// <summary>Gets the error code, such as <c>XQTY0024</c>.</summary>
    internal string Code { get; }
}
#pragma warning restore CA1032, CA1064, RCS1194
