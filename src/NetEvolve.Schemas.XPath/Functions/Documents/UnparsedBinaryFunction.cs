namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:unparsed-binary($source as xs:string?) as xs:base64Binary?</c> (Functions and Operators 4.0): the octets of the resource that
/// the reference names, loaded through the resolver of the evaluation context and pooled with the text functions. The empty sequence gives
/// the empty sequence. It is available in XPath 4.0 only.
/// </summary>
/// <remarks>
/// <para>
/// Errors: FOUT1170 when the resource cannot be retrieved: the reference is no URI reference or has a fragment identifier, it is relative
/// and the function holds no absolute static base URI, the context has no resolver, the resolver denies or does not know the resource, or
/// the resource exceeds the size limit. The default resolver denies every URI, so nothing is accessed.
/// </para>
/// <para>Limitation: a fragment identifier is refused, which the specification leaves implementation-defined.</para>
/// </remarks>
internal sealed class UnparsedBinaryFunction : DocumentFunction
{
    /// <summary>Initializes a new instance of the <see cref="UnparsedBinaryFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    public UnparsedBinaryFunction(StaticBase staticBaseUri = default)
        : base("unparsed-binary", 1, 1, [OptionalString], staticBaseUri, null) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">The resource cannot be retrieved (FOUT1170).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (invocation.Arguments[0].IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        var reference = Text(invocation.Arguments[0]);
        if (
            ResourceUris.Resolve(reference, StaticBaseUri, out var absolute) != ResourceUriStatus.Resolved
            || invocation.Context.ResourceResolver is not { } resolver
            || !DocumentPool
                .For(invocation.Context)
                .TryGetBytes(resolver, reference, StaticBaseUri, absolute!, out var content)
        )
        {
            throw DocumentErrors.Exception(DocumentErrors.FOUT1170);
        }

        invocation.Result = XdmSequence.Create(
            XdmItem.FromBinary(new XsdBinary(content.ToArray()), BinaryKind.Base64Binary)
        );
        return XPathEvaluationStatus.Ok;
    }
}
