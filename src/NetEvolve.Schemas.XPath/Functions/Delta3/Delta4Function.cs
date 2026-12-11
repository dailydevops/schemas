namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>The base of the functions that Functions and Operators 4.0 adds to the <c>fn</c> namespace: each one is visible in XPath 4.0 only (#50).</summary>
internal abstract class Delta4Function : Delta3Function
{
    /// <summary>Initializes a new instance of the <see cref="Delta4Function"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments.</param>
    /// <param name="parameters">The declared parameter types.</param>
    protected Delta4Function(string localName, int minArity, int maxArity, IReadOnlyList<XPathParameterType> parameters)
        : base(localName, minArity, maxArity, parameters) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;
}
