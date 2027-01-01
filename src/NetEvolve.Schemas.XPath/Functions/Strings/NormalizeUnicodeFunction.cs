namespace NetEvolve.Schemas.XPath.Functions.Strings;

using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// <c>fn:normalize-unicode</c> (Functions and Operators 1.0, 7.4.5): the argument in the normalization form of the second argument,
/// NFC by default. The form name is trimmed of white space and compared without regard to the case of the ASCII letters; the
/// zero-length form means no normalization; FULLY-NORMALIZED is NFC with a space before a leading composing character (DEF-75, #87);
/// any other form is FOCH0003, which is raised before the argument is read, so it is also raised for the empty sequence.
/// </summary>
internal sealed class NormalizeUnicodeFunction : TextFunction
{
    /// <summary>Initializes a new instance of the <see cref="NormalizeUnicodeFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose form argument may be the empty sequence, which selects the form NFC.</param>
    public NormalizeUnicodeFunction(bool xpath4 = false)
        : base("normalize-unicode", 1, 2, [OptionalString, xpath4 ? OptionalString : OneString]) => _xpath4 = xpath4;

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var form = UnicodeNormalizationForm.Nfc;
        var none = false;
        if (invocation.Arguments.Length > 1 && !(_xpath4 && invocation.Arguments[1].IsEmpty))
        {
            var name = Text(invocation.Arguments[1]).AsSpan();
            none = IsBlank(name);
            if (!none && !UnicodeNormalization.TryParseForm(name, out form))
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOCH0003);
            }
        }

        var text = Text(invocation.Arguments[0]);
        Return(ref invocation, none ? text : UnicodeNormalization.Normalize(text, form, invocation.Context.Limits));
        return XPathEvaluationStatus.Ok;
    }

    private static bool IsBlank(System.ReadOnlySpan<char> name)
    {
        foreach (var unit in name)
        {
            if (!WhitespaceNormalizer.IsXmlSpace(unit))
            {
                return false;
            }
        }

        return true;
    }
}
