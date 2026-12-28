namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The <c>use-accumulators</c> attribute (XSLT 3.0 section 18.2.2): <c>#all</c> or a list of names of declared accumulators. It
/// says which accumulators apply to a streamed document (#2509).
/// </summary>
internal static class XsltUseAccumulators
{
    private static readonly char[] Whitespace = [' ', '\t', '\r', '\n'];

    /// <summary>Reads the attribute of the element; an absent one names no accumulator.</summary>
    /// <param name="context">The compile context of the element.</param>
    /// <param name="names">The expanded names.</param>
    /// <param name="report">Whether an invalid list is reported; a check before the compile of the instruction leaves that to it.</param>
    /// <returns><see langword="false"/> for an invalid list (XTSE3300).</returns>
    internal static bool TryRead(XsltCompileContext context, out XPathQName[] names, bool report = true)
    {
        names = [];
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "use-accumulators", out var text))
        {
            return true;
        }

        var declared = new HashSet<XPathQName>();
        foreach (var (name, _) in context.Accumulators)
        {
            _ = declared.Add(name);
        }

        var tokens = text.Split(Whitespace, StringSplitOptions.RemoveEmptyEntries);
        var listed = new HashSet<XPathQName>();
        if (tokens.Length == 1 && string.Equals(tokens[0], "#all", StringComparison.Ordinal))
        {
            listed = declared;
        }
        else
        {
            foreach (var token in tokens)
            {
                if (!TryExpand(element, token, out var name) || !declared.Contains(name) || !listed.Add(name))
                {
                    if (report)
                    {
                        XsltProblems.Report(
                            context.Problems,
                            SchematronDiagnosticCodes.AttributeInvalid,
                            $"The token '{token}' of use-accumulators is not the name of a declared accumulator, or it is listed twice.",
                            element,
                            "XTSE3300"
                        );
                    }

                    return false;
                }
            }
        }

        names = new XPathQName[listed.Count];
        listed.CopyTo(names);
        return true;
    }

    /// <summary>Expands a QName or <c>Q{uri}local</c> name; a name without a prefix has no namespace.</summary>
    /// <param name="element">The element that binds the prefix.</param>
    /// <param name="text">The name as written.</param>
    /// <param name="name">The expanded name.</param>
    /// <returns><see langword="false"/> for an invalid name or an unbound prefix.</returns>
    internal static bool TryExpand(XPathNode element, string text, out XPathQName name)
    {
        name = default;
        var close = text.StartsWith("Q{", StringComparison.Ordinal) ? text.AsSpan().IndexOf('}') : -1;
        if (close > 0)
        {
            var rest = text.Substring(close + 1);
            if (!XsltElementReader.TryParseQName(rest, out var none, out _) || none is not null)
            {
                return false;
            }

            name = new XPathQName(text.Substring(2, close - 2), rest);
            return true;
        }

        if (!XsltElementReader.TryParseQName(text, out var prefix, out var local))
        {
            return false;
        }

        var namespaceName = string.Empty;
        if (prefix is not null && !XsltElementReader.TryResolvePrefix(element, prefix, out namespaceName))
        {
            return false;
        }

        name = new XPathQName(namespaceName, local);
        return true;
    }
}
