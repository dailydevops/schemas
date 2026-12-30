namespace NetEvolve.Schemas.XPath.Functions.Binary;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A function of the EXPath Binary Module 4.0 (<c>http://expath.org/ns/binary</c>, qt4cg/qtspecs commit
/// f0c99407a0db5b0f23fe892f2c6a66602aaece49): available in XPath 4.0 only. The functions work on values in memory and do no I/O. The
/// binary arguments are declared as <c>xs:anyAtomicType</c> and checked by the body, because the function conversion has no union of
/// <c>xs:hexBinary</c> and <c>xs:base64Binary</c>.
/// </summary>
/// <remarks>
/// Limitation: an argument of type <c>xs:untypedAtomic</c> is a type error (XPTY0004) and is not cast to a binary type; the results that
/// the specification types <c>xs:unsignedByte</c> are <c>xs:integer</c> items.
/// </remarks>
internal sealed class BinaryFunction : XPathFunction
{
    private readonly BinaryImplementation _implementation;

    /// <summary>Initializes a new instance of the <see cref="BinaryFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The number of required parameters.</param>
    /// <param name="parameters">The parameters in order; the optional ones follow the required ones.</param>
    /// <param name="implementation">The body.</param>
    public BinaryFunction(
        string localName,
        int minArity,
        IReadOnlyList<XPathParameterType> parameters,
        BinaryImplementation implementation
    )
        : base(new XPathQName(BinaryErrors.Namespace, localName), minArity, parameters.Count, parameters)
    {
        ArgumentNullException.ThrowIfNull(implementation);

        _implementation = implementation;
    }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = _implementation(invocation.Context, invocation.Arguments);
        return XPathEvaluationStatus.Ok;
    }
}
