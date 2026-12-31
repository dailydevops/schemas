namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:char</c> (Functions and Operators 4.0): the string for a code point (an integer), an HTML5 character reference name (without the
/// ampersand and the semicolon, case-sensitive; a name of more than one code point gives all of them), or one of the escapes <c>\n</c>, <c>\r</c>,
/// <c>\t</c>, <c>\b</c>, and <c>\f</c>. The result must consist of permitted characters of XML; anything else is FOCH0001. A value of any
/// other type is XPTY0004.
/// </summary>
/// <remarks>
/// The permitted characters are those of XML 1.1 (#3470), so <c>\b</c> (U+0008) and <c>\f</c> (U+000C) and the other control characters
/// except U+0000 are valid. Only the names of the HTML5 table are recognized.
/// </remarks>
internal sealed class CharFunction : Xpath4TextFunction
{
    /// <summary>Initializes a new instance of the <see cref="CharFunction"/> class.</summary>
    public CharFunction()
        : base("char", 1, 1, [new XPathParameterType(XPathItemType.AnyAtomic, Occurrence.ExactlyOne)]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var item = invocation.Arguments[0][0];
        if (item.TypeId == XdmTypeId.XsInteger || XdmTypes.IsDerivedFrom(item.TypeId, XdmTypeId.XsInteger))
        {
            // An integer beyond 64 bits is out of range as well.
            if (
                !item.TryGetInteger(out var codePoint)
                || codePoint < 0
                || codePoint > 0x10FFFF
                || !XmlCharClass.IsChar11((int)codePoint)
            )
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOCH0001);
            }

            Return(ref invocation, char.ConvertFromUtf32((int)codePoint));
            return XPathEvaluationStatus.Ok;
        }

        if (
            !item.TryGetString(out var name)
            && item.TypeId != XdmTypeId.UntypedAtomic
            && item.TypeId != XdmTypeId.AnyUri
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        name ??= StringFunction.OfAtomic(in item);
        var result = name switch
        {
            "\\n" => "\n",
            "\\r" => "\r",
            "\\t" => "\t",
            "\\b" => "\b",
            "\\f" => "\f",
            _ => Lookup(name),
        };
        Return(ref invocation, result);
        return XPathEvaluationStatus.Ok;
    }

    private static string Lookup(string name)
    {
        var index = Array.BinarySearch(Html5CharacterReferences.Names, name, StringComparer.Ordinal);
        if (index < 0)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOCH0001);
        }

        var value = Html5CharacterReferences.Values[index];
        var at = 0;
        while (at < value.Length)
        {
            if (!XmlCharClass.IsChar11(CodePoints.Next(value.AsSpan(), ref at)))
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOCH0001);
            }
        }

        return value;
    }
}
