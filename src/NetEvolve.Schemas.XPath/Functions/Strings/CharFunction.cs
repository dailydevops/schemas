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
/// <c>fn:char</c> (Functions and Operators 4.0, 5.3): the string for a code point (an integer), an HTML5 character reference name (without the
/// ampersand and the semicolon, case-sensitive; a name of more than one code point gives all of them), or one of the escapes <c>\n</c>, <c>\r</c>,
/// <c>\t</c>, <c>\b</c>, and <c>\f</c>. The result must consist of permitted characters of XML; anything else is FOCH0001. A value of any
/// other type is XPTY0004.
/// </summary>
/// <remarks>
/// Limitation: the draft lists <c>\b</c> (U+0008) and <c>\f</c> (U+000C) as escapes and also requires every result character to be
/// permitted, which U+0008 and U+000C are not in XML 1.0 (and in this engine). The permitted-character rule wins, so those two escapes are FOCH0001
/// (the same as <c>fn:char(8)</c> and <c>fn:char(12)</c>). Only the names of the HTML5 table are recognized.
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
                || !XmlCharClass.IsChar((int)codePoint)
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
            if (!XmlCharClass.IsChar(CodePoints.Next(value.AsSpan(), ref at)))
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOCH0001);
            }
        }

        return value;
    }
}
