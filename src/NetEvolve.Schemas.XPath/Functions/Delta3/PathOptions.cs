namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Uris;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The option map of <c>fn:path</c> (Functions and Operators 4.0): <c>origin</c> is a node that must be an ancestor of the node, <c>lexical</c>
/// and <c>indexes</c> are booleans, and <c>namespaces</c> is a map from prefixes to namespace URIs. A key that the function does not know is a type
/// error unless it is an <c>xs:QName</c> in a namespace, as the option parameter conventions say.
/// </summary>
internal sealed class PathOptions
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    private readonly Dictionary<string, string>? _prefixes;
    private readonly string? _defaultNamespace;

    private PathOptions(
        XPathNode origin,
        XdmJNode? jnodeOrigin,
        bool hasOrigin,
        bool lexical,
        bool indexes,
        Dictionary<string, string>? prefixes,
        string? defaultNamespace
    )
    {
        Origin = origin;
        JNodeOrigin = jnodeOrigin;
        HasOrigin = hasOrigin;
        Lexical = lexical;
        Indexes = indexes;
        _prefixes = prefixes;
        _defaultNamespace = defaultNamespace;
    }

    /// <summary>Gets the options of a call without an option map.</summary>
    internal static PathOptions Default { get; } = new(default, null, false, false, true, null, null);

    /// <summary>Gets the node of the option <c>origin</c> when it is an XNode.</summary>
    internal XPathNode Origin { get; }

    /// <summary>Gets the node of the option <c>origin</c> when it is a JNode.</summary>
    internal XdmJNode? JNodeOrigin { get; }

    /// <summary>Gets a value indicating whether the option <c>origin</c> names a node.</summary>
    internal bool HasOrigin { get; }

    /// <summary>Gets the option <c>lexical</c>.</summary>
    internal bool Lexical { get; }

    /// <summary>Gets the option <c>indexes</c>.</summary>
    internal bool Indexes { get; }

    /// <summary>Reads an option map.</summary>
    /// <param name="argument">The argument; the empty sequence stands for the empty map.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">The argument is no map, a key is no string or unknown, or a value has the wrong type (XPTY0004, FORG0001).</exception>
    internal static PathOptions Read(in XdmSequence argument)
    {
        if (argument.IsEmpty)
        {
            return Default;
        }

        if (!XdmMap.TryRead(argument, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var origin = default(XPathNode);
        XdmJNode? jnodeOrigin = null;
        var hasOrigin = false;
        var lexical = false;
        var indexes = true;
        Dictionary<string, string>? prefixes = null;
        string? defaultNamespace = null;
        var entries = map!.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            if (entries[i].Key.TryGetQName(out var qname) && !string.IsNullOrEmpty(qname!.Name.NamespaceName))
            {
                continue;
            }

            if (!UriValues.TryGetText(entries[i].Key, out var key))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            var value = entries[i].Value;
            if (string.Equals(key, "origin", StringComparison.Ordinal))
            {
                if (value.Count == 1 && value[0].TryGetJNode(out var jnode))
                {
                    jnodeOrigin = jnode.Node;
                }
                else if (value.Count > 1 || (value.Count == 1 && !value[0].TryGetNode(out origin)))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                hasOrigin = value.Count == 1;
            }
            else if (string.Equals(key, "lexical", StringComparison.Ordinal))
            {
                lexical = ReadBoolean(value);
            }
            else if (string.Equals(key, "indexes", StringComparison.Ordinal))
            {
                indexes = ReadBoolean(value);
            }
            else if (string.Equals(key, "namespaces", StringComparison.Ordinal))
            {
                ReadNamespaces(value, out prefixes, out defaultNamespace);
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        return new PathOptions(origin, jnodeOrigin, hasOrigin, lexical, indexes, prefixes, defaultNamespace);
    }

    /// <summary>Writes the name of a function of the <c>fn</c> namespace the way a path names it: <c>fn:</c> for the option <c>lexical</c>, a prefix or none that the option <c>namespaces</c> maps, and else <c>Q{uri}</c> notation.</summary>
    /// <param name="local">The local name, <c>root</c> or <c>local-name</c>.</param>
    /// <returns>The name.</returns>
    internal string FunctionName(string local)
    {
        if (Lexical)
        {
            return "fn:" + local;
        }

        if (_prefixes is not null && _prefixes.TryGetValue(FunctionNamespace, out var prefix))
        {
            return prefix + ":" + local;
        }

        if (string.Equals(_defaultNamespace, FunctionNamespace, StringComparison.Ordinal))
        {
            return local;
        }

        return "Q{" + FunctionNamespace + "}" + local;
    }

    /// <summary>Gets the name of an element in a path.</summary>
    /// <param name="lexicalName">The result of <c>fn:name</c> for the element.</param>
    /// <param name="uri">The namespace URI of the element.</param>
    /// <param name="local">The local name of the element.</param>
    /// <returns>The name.</returns>
    internal string ElementName(string lexicalName, string uri, string local)
    {
        if (Lexical)
        {
            return lexicalName;
        }

        if (_prefixes is not null)
        {
            if (uri.Length > 0)
            {
                if (_prefixes.TryGetValue(uri, out var prefix))
                {
                    return prefix + ":" + local;
                }

                if (string.Equals(_defaultNamespace, uri, StringComparison.Ordinal))
                {
                    return local;
                }
            }
            else if (string.IsNullOrEmpty(_defaultNamespace))
            {
                return local;
            }
        }

        return "Q{" + uri + "}" + local;
    }

    /// <summary>Gets the name of an attribute in a path, without the character <c>@</c>.</summary>
    /// <param name="lexicalName">The result of <c>fn:name</c> for the attribute.</param>
    /// <param name="uri">The namespace URI of the attribute.</param>
    /// <param name="local">The local name of the attribute.</param>
    /// <returns>The name.</returns>
    internal string AttributeName(string lexicalName, string uri, string local)
    {
        if (Lexical)
        {
            return lexicalName;
        }

        if (uri.Length == 0)
        {
            return local;
        }

        return _prefixes is not null && _prefixes.TryGetValue(uri, out var prefix)
            ? prefix + ":" + local
            : "Q{" + uri + "}" + local;
    }

    private static bool ReadBoolean(in XdmSequence value) =>
        value.Count == 1 ? UriValues.Boolean(value[0]) : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    // The map of prefixes to URIs becomes a map of URIs to the smallest prefix, so a choice among several prefixes of one URI is the same on every call; the empty
    // prefix is the default namespace, and the empty URI maps to no namespace at all.
    private static void ReadNamespaces(
        in XdmSequence value,
        out Dictionary<string, string>? prefixes,
        out string? defaultNamespace
    )
    {
        prefixes = null;
        defaultNamespace = null;
        if (value.IsEmpty)
        {
            return;
        }

        if (value.Count != 1 || !XdmMap.TryRead(value, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        prefixes = new Dictionary<string, string>(StringComparer.Ordinal);
        var entries = map!.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            if (!UriValues.TryGetText(entries[i].Key, out var prefix) || entries[i].Value.Count != 1)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            var uri = UriValues.Text(entries[i].Value[0]);
            if (prefix!.Length == 0)
            {
                defaultNamespace = uri;
            }
            else if (!IsNcName(prefix))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
            else if (
                uri.Length > 0
                && (!prefixes.TryGetValue(uri, out var known) || string.CompareOrdinal(prefix, known) < 0)
            )
            {
                prefixes[uri] = prefix;
            }
        }
    }

    private static bool IsNcName(string text) => XmlNames.IsNCName(text.AsSpan());
}
