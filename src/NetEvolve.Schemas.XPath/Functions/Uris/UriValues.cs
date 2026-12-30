namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System;
using System.Globalization;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Reads the values of the option map of <c>fn:parse-uri</c> and <c>fn:build-uri</c> and the fields of the record that <c>fn:build-uri</c> takes
/// as the coercion rules of XPath 4.0 require: an <c>xs:untypedAtomic</c> value is cast to the required type (FORG0001 when it does not fit), an
/// <c>xs:anyURI</c> value is promoted to <c>xs:string</c>, and any other type is a type error (XPTY0004).
/// </summary>
internal static class UriValues
{
    /// <summary>Reads the text of an <c>xs:string</c>, an <c>xs:untypedAtomic</c>, or an <c>xs:anyURI</c> item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="text">The text, <see langword="null"/> when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the item is one of the three types.</returns>
    internal static bool TryGetText(in XdmItem item, out string? text)
    {
        if (item.TryGetString(out text) || item.TryGetUntypedAtomic(out text) || item.TryGetAnyUri(out text))
        {
            text ??= string.Empty;
            return true;
        }

        text = null;
        return false;
    }

    /// <summary>Reads exactly one item as <c>xs:string</c>.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The text.</returns>
    /// <exception cref="XPathException">The item is of no string type (XPTY0004).</exception>
    internal static string Text(in XdmItem item) =>
        TryGetText(item, out var text) ? text! : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    /// <summary>Reads exactly one item as <c>xs:boolean</c>.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The item is of no boolean or untyped type (XPTY0004), or an untyped value is no boolean (FORG0001).</exception>
    internal static bool Boolean(in XdmItem item)
    {
        if (item.TryGetBoolean(out var flag))
        {
            return flag;
        }

        if (item.TryGetUntypedAtomic(out var text))
        {
            switch (text!.Trim(' ', '\t', '\r', '\n'))
            {
                case "true":
                case "1":
                    return true;
                case "false":
                case "0":
                    return false;
                default:
                    throw XPathErrors.Exception(XPathErrorCodes.FORG0001);
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    /// <summary>Reads exactly one item as <c>xs:integer</c> and returns its decimal digits.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The value as invariant decimal text.</returns>
    /// <exception cref="XPathException">The item is of no integer or untyped type (XPTY0004), or an untyped value is no integer (FORG0001).</exception>
    internal static string Integer(in XdmItem item)
    {
        if (item.TryGetInteger(out var number))
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        if (item.TryGetBigInteger(out var big))
        {
            return big.ToString(CultureInfo.InvariantCulture);
        }

        if (item.TryGetUntypedAtomic(out var text))
        {
            var trimmed = text!.Trim(' ', '\t', '\r', '\n');
            var start = trimmed.Length > 0 && trimmed[0] is '+' or '-' ? 1 : 0;
            if (trimmed.Length == start)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FORG0001);
            }

            for (var i = start; i < trimmed.Length; i++)
            {
                if (trimmed[i] is < '0' or > '9')
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FORG0001);
                }
            }

            return trimmed[0] == '+' ? trimmed.Substring(1) : trimmed;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
