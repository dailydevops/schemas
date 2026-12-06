namespace NetEvolve.Schemas.XPath.Functions.QNames;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The base of <c>fn:prefix-from-QName</c>, <c>fn:local-name-from-QName</c>, and <c>fn:namespace-uri-from-QName</c> (Functions and
/// Operators 1.0, 11.2): each reads one part of an <c>xs:QName?</c> argument; the empty sequence gives the empty sequence.
/// </summary>
/// <remarks>
/// An <c>xs:untypedAtomic</c> argument, which an atomized node is, cannot be cast to the namespace-sensitive <c>xs:QName</c>: XPath 3.0
/// and later raise XPTY0117 for it (the function conversion rules), XPath 2.0 raises XPTY0004. Each function is registered twice, once for
/// XPath 2.0 and once for XPath 3.0 and 3.1.
/// </remarks>
internal abstract class QNamePartFunction : QNameFunction
{
    /// <summary>Initializes a new instance of the <see cref="QNamePartFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="versions">The language versions the instance serves.</param>
    /// <exception cref="System.ArgumentException"><paramref name="localName"/> is empty.</exception>
    protected QNamePartFunction(string localName, XPathVersionMask versions)
        : base(localName, 1, 1, [OptionalQName]) => Versions = versions;

    /// <inheritdoc />
    public sealed override XPathVersionMask Versions { get; }

    /// <inheritdoc />
    /// <exception cref="XPathException">The argument is a value that is no QName (XPTY0004), or an untyped value under XPath 3.0 and later (XPTY0117).</exception>
    public sealed override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        if (!argument[0].TryGetQName(out var qname))
        {
            throw XPathErrors.Exception(
                argument[0].Kind == XdmItemKind.UntypedAtomic
                && (Versions & XPathVersionMask.V20) == XPathVersionMask.None
                    ? XPathErrorCodes.XPTY0117
                    : XPathErrorCodes.XPTY0004
            );
        }

        invocation.Result = Part(qname!);
        return XPathEvaluationStatus.Ok;
    }

    /// <summary>Reads the part.</summary>
    /// <param name="qname">The QName.</param>
    /// <returns>The part: one item or the empty sequence.</returns>
    protected abstract XdmSequence Part(XdmQName qname);
}
