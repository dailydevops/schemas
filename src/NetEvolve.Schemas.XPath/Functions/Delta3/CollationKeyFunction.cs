namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:collation-key</c> (Functions and Operators 3.1, 5.3.3): the collation key of a string as an <c>xs:base64Binary</c> value. Two
/// strings have equal keys exactly when the collation finds them equal. The optional collation is resolved through the collations of the
/// static context (FOCH0002 when it is not registered), the default collation applies without one, and a collation that gives no key
/// is FOCH0004.
/// </summary>
internal sealed class CollationKeyFunction : Delta3Function, ICollationAware
{
    /// <summary>Initializes a new instance of the <see cref="CollationKeyFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose collation argument may be the empty sequence, which selects the default collation.</param>
    public CollationKeyFunction(bool xpath4 = false)
        : base("collation-key", 1, 2, [OneString, xpath4 ? OptionalString : OneString]) => _xpath4 = xpath4;

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The collation is not registered (FOCH0002) or gives no key (FOCH0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 1);
        _ = invocation.Arguments[0][0].TryGetString(out var text);

        if (!collation.TryGetCollationKey(text!, out var key) || key is null)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOCH0004);
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromBinary(new XsdBinary(key), BinaryKind.Base64Binary));
        return XPathEvaluationStatus.Ok;
    }
}
