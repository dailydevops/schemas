namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>The base of the sequence functions that Functions and Operators 4.0 adds to the <c>fn</c> namespace: each one is visible in XPath 4.0 only (#50, #2774).</summary>
internal abstract class Xpath4SequenceFunction : SequenceFunction
{
    /// <summary>Initializes a new instance of the <see cref="Xpath4SequenceFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments.</param>
    /// <param name="parameters">The declared parameter types.</param>
    protected Xpath4SequenceFunction(
        string localName,
        int minArity,
        int maxArity,
        IReadOnlyList<XPathParameterType> parameters
    )
        : base(localName, minArity, maxArity, parameters) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;
}
