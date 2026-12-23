namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;

/// <summary>
/// <c>fn:collation</c> (Functions and Operators 4.0, 5.2.4): the URI of a Unicode Collation Algorithm collation with the requested
/// properties. It is <c>http://www.w3.org/2013/collation/UCA</c>, followed by a question mark and one <c>keyword=value</c> pair for each entry of
/// the map whose value is not empty, joined by semicolons; a boolean is written <c>yes</c> or <c>no</c>. The function does not check that the
/// result is a collation that the engine knows (<c>fn:collation-available</c> does).
/// </summary>
/// <remarks>
/// Limitation: the draft leaves the order of the parameters open ("may vary"); they are sorted by the ordinal order of the keyword, so the
/// result does not depend on the order of the map. A value that is the zero-length string counts as empty. The characters of a keyword or value
/// that would end it early (<c>;</c>, <c>=</c>, <c>&amp;</c>, <c>#</c>, <c>%</c>, white space, and non-ASCII characters) are percent-encoded.
/// </remarks>
internal sealed class CollationFunction : Xpath4TextFunction
{
    private const string BaseUri = "http://www.w3.org/2013/collation/UCA";

    /// <summary>Initializes a new instance of the <see cref="CollationFunction"/> class.</summary>
    public CollationFunction()
        : base("collation", 1, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ExactlyOne)]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (!XdmMap.TryRead(invocation.Arguments[0], out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var pairs = new List<(string Key, string Value)>();
        foreach (var entry in map!.Entries())
        {
            var key = OptionName(entry.Key);
            var value = entry.Value;
            if (value.IsEmpty)
            {
                continue;
            }

            if (value.Count != 1 || value[0].IsNode || value[0].TryGetFunction(out _))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            var text = value[0].TryGetBoolean(out var flag) ? (flag ? "yes" : "no") : StringFunction.OfAtomic(value[0]);
            if (text.Length > 0)
            {
                pairs.Add((key, text));
            }
        }

        pairs.Sort(static (left, right) => string.CompareOrdinal(left.Key, right.Key));
        var uri = new StringBuilder(BaseUri);
        for (var i = 0; i < pairs.Count; i++)
        {
            _ = uri.Append(i == 0 ? '?' : ';');
            Escape(uri, pairs[i].Key);
            _ = uri.Append('=');
            Escape(uri, pairs[i].Value);
        }

        Return(ref invocation, uri.ToString());
        return XPathEvaluationStatus.Ok;
    }

    private static void Escape(StringBuilder uri, string text)
    {
        var at = 0;
        while (at < text.Length)
        {
            var start = at;
            var codePoint = CodePoints.Next(text.AsSpan(), ref at);
            if (codePoint is > 0x20 and < 0x7F and not (';' or '=' or '&' or '#' or '%'))
            {
                _ = uri.Append((char)codePoint);
                continue;
            }

            foreach (var octet in Encoding.UTF8.GetBytes(text.Substring(start, at - start)))
            {
                _ = uri.Append('%').Append(octet.ToString("X2", CultureInfo.InvariantCulture));
            }
        }
    }
}
