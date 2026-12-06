namespace NetEvolve.Schemas.Schematron.Xslt.UsedPackages;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The <c>names</c> attribute of <c>xsl:accept</c> and <c>xsl:expose</c>: whitespace-separated name tests, which are a QName, an
/// unprefixed name, <c>*</c>, <c>prefix:*</c>, <c>*:local</c>, <c>Q{uri}local</c>, or <c>Q{uri}*</c>, and for a function the suffix
/// <c>#arity</c>. A name test without a wildcard is explicit: it must match a component.
/// </summary>
internal sealed class XsltNameTests
{
    private readonly List<NameTest> _tests;

    private XsltNameTests(List<NameTest> tests) => _tests = tests;

    /// <summary>Reads the name tests.</summary>
    /// <param name="element">The element that holds the attribute, whose in-scope namespaces bind the prefixes.</param>
    /// <param name="names">The attribute value.</param>
    /// <param name="namespaces">The namespaces of the schema, which bind a prefix that the element does not.</param>
    /// <param name="tests">The tests when the result is <see langword="true"/>.</param>
    /// <param name="reason">The reason when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when every token is a name test.</returns>
    internal static bool TryParse(
        XPathNode element,
        string names,
        IReadOnlyList<SchematronNamespace> namespaces,
        out XsltNameTests tests,
        out string reason
    )
    {
        tests = null!;
        reason = string.Empty;
        var list = new List<NameTest>();
        foreach (var token in names.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!TryParseToken(element, token, namespaces, out var test, out reason))
            {
                return false;
            }

            list.Add(test);
        }

        if (list.Count == 0)
        {
            reason = "is empty";
            return false;
        }

        tests = new XsltNameTests(list);
        return true;
    }

    /// <summary>Gets the tokens without a wildcard, for the check that each matched a component.</summary>
    internal int ExplicitCount
    {
        get
        {
            var count = 0;
            foreach (var test in _tests)
            {
                count += test.IsExplicit ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>Marks every explicit test that matches a component.</summary>
    /// <param name="component">The component.</param>
    /// <param name="matched">One flag per test, in order; the length is the number of tests.</param>
    /// <returns><see langword="true"/> when any test matches.</returns>
    internal bool Matches(XsltPackageComponent component, bool[] matched)
    {
        var any = false;
        for (var i = 0; i < _tests.Count; i++)
        {
            if (_tests[i].Matches(component))
            {
                matched[i] = true;
                any = true;
            }
        }

        return any;
    }

    internal int Count => _tests.Count;

    /// <summary>Gets the first explicit test that no component matched, as written.</summary>
    /// <param name="matched">The flags that <see cref="Matches"/> set.</param>
    /// <returns>The token, or <see langword="null"/> when every explicit test matched.</returns>
    internal string? FirstUnmatched(bool[] matched)
    {
        for (var i = 0; i < _tests.Count; i++)
        {
            if (_tests[i].IsExplicit && !matched[i])
            {
                return _tests[i].Text;
            }
        }

        return null;
    }

    private static bool TryParseToken(
        XPathNode element,
        string token,
        IReadOnlyList<SchematronNamespace> namespaces,
        out NameTest test,
        out string reason
    )
    {
        test = default;
        reason = string.Empty;
        var name = token;
        int? arity = null;
        var hash = token.AsSpan().LastIndexOf('#');
        if (hash >= 0)
        {
            if (!XsltPackageVersion.TryParsePart(token.Substring(hash + 1), out var parsed))
            {
                reason = $"has the token '{token}' with an arity that is not a number";
                return false;
            }

            arity = parsed;
            name = token.Substring(0, hash);
        }

        string? uri;
        string? local;
        if (name.StartsWith("Q{", StringComparison.Ordinal) && name.AsSpan().IndexOf('}') is var close and > 0)
        {
            uri = name.Substring(2, close - 2);
            local = name.Substring(close + 1);
        }
        else if (string.Equals(name, "*", StringComparison.Ordinal))
        {
            uri = null;
            local = null;
        }
        else if (name.StartsWith("*:", StringComparison.Ordinal))
        {
            uri = null;
            local = name.Substring(2);
        }
        else
        {
            var colon = name.AsSpan().IndexOf(':');
            if (colon < 0)
            {
                uri = string.Empty;
                local = name;
            }
            else if (!TryResolve(element, name.Substring(0, colon), namespaces, out uri))
            {
                reason = $"has the token '{token}' with a prefix that is not bound to a namespace";
                return false;
            }
            else
            {
                local = name.Substring(colon + 1);
            }
        }

        if (local is { Length: 0 } || (local is not null && !IsNcName(local) && local != "*"))
        {
            reason = $"has the token '{token}', which is not a name test";
            return false;
        }

        test = new NameTest(token, uri, local is "*" ? null : local, arity);
        return true;
    }

    private static bool IsNcName(string text) =>
        XsltElementReader.TryParseQName(text, out var prefix, out _) && prefix is null;

    private static bool TryResolve(
        XPathNode element,
        string prefix,
        IReadOnlyList<SchematronNamespace> namespaces,
        out string? uri
    )
    {
        if (XsltElementReader.TryResolvePrefix(element, prefix, out var bound))
        {
            uri = bound;
            return true;
        }

        for (var i = namespaces.Count - 1; i >= 0; i--)
        {
            if (string.Equals(namespaces[i].Prefix, prefix, StringComparison.Ordinal))
            {
                uri = namespaces[i].NamespaceName;
                return true;
            }
        }

        uri = null;
        return false;
    }

    private readonly struct NameTest
    {
        internal NameTest(string text, string? uri, string? local, int? arity)
        {
            Text = text;
            Uri = uri;
            Local = local;
            Arity = arity;
        }

        internal string Text { get; }

        internal string? Uri { get; }

        internal string? Local { get; }

        internal int? Arity { get; }

        internal bool IsExplicit => Uri is not null && Local is not null;

        internal bool Matches(XsltPackageComponent component) =>
            (Uri is null || string.Equals(Uri, component.Name.NamespaceName, StringComparison.Ordinal))
            && (Local is null || string.Equals(Local, component.Name.LocalName, StringComparison.Ordinal))
            && (Arity is null || (component.IsFunction && Arity == component.Arity));
    }
}
