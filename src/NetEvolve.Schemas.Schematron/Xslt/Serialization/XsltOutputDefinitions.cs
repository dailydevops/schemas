namespace NetEvolve.Schemas.Schematron.Xslt.Serialization;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The output definitions of a stylesheet (XSLT 3.0 section 26): the <c>xsl:output</c> declarations of the principal module and of the
/// modules it includes or imports (the declarations of each used package form definitions of their own, <see cref="ForOwner"/>), grouped by name and merged by import precedence, each as the parameter map that
/// <c>fn:serialize</c> reads (<c>SerializationParameters</c>), and the character maps with the <c>xsl:output-character</c> mappings
/// expanded. The unnamed definition is the one of the principal result; a named one is selected by the <c>format</c> attribute of
/// <c>xsl:result-document</c>.
/// </summary>
/// <remarks>
/// Static errors: XTSE1560 (two declarations of one definition and one precedence give different values), XTSE1580 (two character
/// maps of one name and one precedence), XTSE1590 (a reference to an undeclared character map), XTSE1600 (a character map that
/// references itself). Only the parameters <c>method</c>, <c>item-separator</c>, <c>indent</c>, <c>omit-xml-declaration</c>,
/// <c>cdata-section-elements</c>, <c>suppress-indentation</c>, <c>use-character-maps</c>, <c>version</c>, <c>standalone</c>, <c>doctype-public</c>, <c>doctype-system</c>, <c>encoding</c>, <c>normalization-form</c>, <c>byte-order-mark</c>, <c>html-version</c>, <c>include-content-type</c>, <c>media-type</c>, <c>escape-uri-attributes</c>, <c>json-node-output-method</c>, and <c>allow-duplicate-names</c> reach the serializer,
/// and so do the parameters of XSLT 4.0 <c>canonical</c>, <c>escape-solidus</c>, <c>json-lines</c>, <c>indent-unit</c>, <c>indent-attributes</c>, <c>line-ending</c>, <c>csv-separator</c>,
/// <c>csv-quote-character</c>, and <c>csv-header</c> (#2989); the reader of the parameters ignores them under the 3.1 profile. The serializer applies <c>canonical</c> (Canonical XML 1.1 for xml and xhtml, RFC 8785 for json) under the 4.0 profile only (#3396).
/// </remarks>
internal sealed class XsltOutputDefinitions
{
    private const string Cdata = "cdata-section-elements";
    private const string Suppress = "suppress-indentation";
    private const string Maps = "use-character-maps";

    private static readonly string[] Flags =
    [
        "canonical",
        "indent",
        "omit-xml-declaration",
        "byte-order-mark",
        "include-content-type",
        "escape-uri-attributes",
        "escape-solidus",
        "json-lines",
        "indent-attributes",
        "csv-header",
        "allow-duplicate-names",
    ];

    // The strings of XSLT 4.0 that are kept as written: a separator may be a space, and an indent unit is made of spaces.
    private static readonly string[] Verbatim = ["indent-unit", "line-ending", "csv-separator", "csv-quote-character"];

    // The attributes whose values must not conflict (XTSE1560); the three list attributes are cumulative.
    private static readonly string[] Single =
    [
        "allow-duplicate-names",
        "build-tree",
        "byte-order-mark",
        "canonical",
        "csv-header",
        "csv-quote-character",
        "csv-separator",
        "doctype-public",
        "doctype-system",
        "encoding",
        "escape-solidus",
        "escape-uri-attributes",
        "html-version",
        "include-content-type",
        "indent",
        "indent-attributes",
        "indent-unit",
        "item-separator",
        "json-lines",
        "json-node-output-method",
        "line-ending",
        "media-type",
        "method",
        "normalization-form",
        "omit-xml-declaration",
        "output-version",
        "standalone",
        "undeclare-prefixes",
        "version",
    ];

    private readonly Dictionary<string, XdmMap> _named;
    private readonly Dictionary<string, XPathNode> _characterMaps;

    private Dictionary<string, XsltOutputDefinitions>? _packages;

    private XsltOutputDefinitions(
        XdmMap unnamed,
        Dictionary<string, XdmMap> named,
        Dictionary<string, XPathNode> characterMaps
    )
    {
        Unnamed = unnamed;
        _named = named;
        _characterMaps = characterMaps;
    }

    /// <summary>Gets the parameters of the unnamed output definition.</summary>
    internal XdmMap Unnamed { get; }

    /// <summary>Reads the output definitions; every static error is reported to <paramref name="problems"/>.</summary>
    /// <param name="declarations">The declarations of the stylesheet.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="loader">The loader of the documents that <c>parameter-document</c> names (#2768), or <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <param name="definitions">The definitions, or <see langword="null"/> after a problem.</param>
    /// <returns><see langword="true"/> when the declarations are valid.</returns>
    internal static bool TryRead(
        IReadOnlyList<XsltModuleDeclaration> declarations,
        IProblemSink problems,
        IModuleLoader? loader,
        CancellationToken cancellationToken,
        out XsltOutputDefinitions definitions
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(declarations);
        ArgumentNullException.ThrowIfNull(problems);

        definitions = null!;
        // The declarations of the principal module come first; a used package has the definitions of its own (XSLT 3.0, 3.5).
        var principal = new List<XsltModuleDeclaration>();
        var owned = new Dictionary<string, List<XsltModuleDeclaration>>(StringComparer.Ordinal);
        foreach (var declaration in declarations)
        {
            if (declaration.Owner.Length == 0)
            {
                principal.Add(declaration);
            }
            else if (!XsltPackageViews.IsOriginal(declaration.Owner))
            {
                if (!owned.TryGetValue(declaration.Owner, out var list))
                {
                    owned[declaration.Owner] = list = [];
                }

                list.Add(declaration);
            }
        }

        var ok = TryReadOwner(principal, problems, loader, cancellationToken, out var read);
        foreach (var package in owned)
        {
            ok &= TryReadOwner(package.Value, problems, loader, cancellationToken, out var packageRead);
            (read._packages ??= new Dictionary<string, XsltOutputDefinitions>(StringComparer.Ordinal))[package.Key] =
                packageRead;
        }

        definitions = read;
        return ok;
    }

    /// <summary>Gets the output definitions that apply to the declarations of an owner: those of the owner itself, never those of another package or of the principal module.</summary>
    /// <param name="owner">The owner of the declaration that holds the instruction: the empty string for the principal module, the system identifier of a used package otherwise.</param>
    /// <returns>The definitions of the owner; the defaults for a package without declarations.</returns>
    internal XsltOutputDefinitions ForOwner(string owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        owner = XsltPackageViews.PackageOf(owner);
        if (owner.Length == 0)
        {
            return this;
        }

        if (_packages is not null && _packages.TryGetValue(owner, out var own))
        {
            return own;
        }

        // No declaration: the defaults.
        return new XsltOutputDefinitions(
            Put(XdmMap.Empty, "omit-xml-declaration", XdmItem.FromBoolean(false)),
            new Dictionary<string, XdmMap>(StringComparer.Ordinal),
            new Dictionary<string, XPathNode>(StringComparer.Ordinal)
        );
    }

    private static bool TryReadOwner(
        List<XsltModuleDeclaration> owned,
        IProblemSink problems,
        IModuleLoader? loader,
        CancellationToken cancellationToken,
        out XsltOutputDefinitions definitions
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Lowest precedence first; the order of the walk is kept within one precedence (a stable sort).
        var items = new List<XsltModuleDeclaration>();
        foreach (var declaration in owned)
        {
            // A stable insertion sort by precedence.
            var at = items.Count;
            while (at > 0 && items[at - 1].Precedence > declaration.Precedence)
            {
                at--;
            }

            items.Insert(at, declaration);
        }

        var ok = TryCollectMaps(items, problems, out var characterMaps);
        var groups = new Dictionary<string, List<XsltModuleDeclaration>>(StringComparer.Ordinal);
        const string unnamedKey = "";
        groups[unnamedKey] = [];
        foreach (var item in items)
        {
            if (!XsltElementReader.IsXslt(item.Element.Node, "output"))
            {
                continue;
            }

            var key = unnamedKey;
            if (XsltElementReader.TryGetAttribute(item.Element, "name", out var name))
            {
                var expanded = ExpandName(item.Element, name);
                if (expanded is null)
                {
                    continue; // reported by the compile of the declaration
                }

                key = expanded;
            }

            if (!groups.TryGetValue(key, out var list))
            {
                groups[key] = list = [];
            }

            list.Add(item);
        }

        var named = new Dictionary<string, XdmMap>(StringComparer.Ordinal);
        var unnamed = XdmMap.Empty;
        foreach (var group in groups)
        {
            var key = group.Key;
            var list = group.Value;
            ok &= TryMerge(list, characterMaps, problems, loader, cancellationToken, out var map);
            if (key.Length == 0)
            {
                unnamed = map;
            }
            else
            {
                named[key] = map;
            }
        }

        definitions = new XsltOutputDefinitions(unnamed, named, characterMaps);
        return ok;
    }

    /// <summary>Gets the parameters of an output definition.</summary>
    /// <param name="format">The expanded name <c>Q{uri}local</c>, or <see langword="null"/> for the unnamed definition.</param>
    /// <param name="parameters">The parameters.</param>
    /// <returns><see langword="false"/> when no definition has the name.</returns>
    internal bool TryGet(string? format, out XdmMap parameters)
    {
        if (format is null)
        {
            parameters = Unnamed;
            return true;
        }

        return _named.TryGetValue(format, out parameters!);
    }

    /// <summary>Expands the named character maps to the mapping from a character to its string; a later map wins over an earlier one.</summary>
    /// <param name="names">The expanded names of the character maps, in order.</param>
    /// <param name="characters">The mappings.</param>
    /// <param name="missing">The first name that no character map has.</param>
    /// <returns><see langword="false"/> when a name is not declared.</returns>
    internal bool TryExpand(IEnumerable<string> names, out XdmMap characters, out string? missing)
    {
        ArgumentNullException.ThrowIfNull(names);

        var result = new[] { XdmMap.Empty };
        missing = null;
        foreach (var name in names)
        {
            if (!_characterMaps.TryGetValue(name, out var element))
            {
                missing = name;
                characters = XdmMap.Empty;
                return false;
            }

            Expand(element, _characterMaps, result);
        }

        characters = result[0];
        return true;
    }

    /// <summary>The expanded name <c>Q{uri}local</c> of a lexical QName or an EQName, or <see langword="null"/> when it is neither or its prefix is unbound.</summary>
    internal static string? ExpandName(XPathNode element, string text)
    {
        var token = text.Trim();
        if (token.StartsWith("Q{", StringComparison.Ordinal))
        {
            var close = token.AsSpan().IndexOf('}');
            var local = close < 0 ? string.Empty : token.Substring(close + 1);
            return close > 1 && XsltElementReader.TryParseQName(local, out var prefix, out _) && prefix is null
                ? token
                : null;
        }

        if (!XsltElementReader.TryParseQName(token, out var lexicalPrefix, out var lexicalLocal))
        {
            return null;
        }

        var uri = string.Empty;
        return lexicalPrefix is not null && !XsltElementReader.TryResolvePrefix(element, lexicalPrefix, out uri)
            ? null
            : "Q{" + uri + "}" + lexicalLocal;
    }

    private static bool TryCollectMaps(
        List<XsltModuleDeclaration> items,
        IProblemSink problems,
        out Dictionary<string, XPathNode> winners
    )
    {
        var ok = true;
        winners = new Dictionary<string, XPathNode>(StringComparer.Ordinal);
        var precedences = new Dictionary<string, int>(StringComparer.Ordinal);
        var tied = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (
                !XsltElementReader.IsXslt(item.Element.Node, "character-map")
                || !XsltElementReader.TryGetAttribute(item.Element, "name", out var text)
                || ExpandName(item.Element, text) is not { } name
            )
            {
                continue;
            }

            // The items ascend in precedence: a later one has the same or a higher precedence.
            if (precedences.TryGetValue(name, out var seen) && seen == item.Precedence)
            {
                _ = tied.Add(name);
            }
            else
            {
                _ = tied.Remove(name);
            }

            precedences[name] = item.Precedence;
            winners[name] = item.Element;
        }

        foreach (var name in tied)
        {
            Report(
                problems,
                winners[name],
                $"The stylesheet has two xsl:character-map declarations named '{name}' with the same import precedence (XTSE1580).",
                "XTSE1580"
            );
            ok = false;
        }

        foreach (var winner in winners)
        {
            var name = winner.Key;
            var element = winner.Value;
            foreach (var reference in References(element))
            {
                if (!winners.ContainsKey(reference))
                {
                    Report(
                        problems,
                        element,
                        $"The xsl:character-map '{name}' uses the undeclared character map '{reference}' (XTSE1590).",
                        "XTSE1590"
                    );
                    ok = false;
                }
            }
        }

        if (ok)
        {
            foreach (var winner in winners)
            {
                var name = winner.Key;
                var element = winner.Value;
                if (IsCircular(name, name, winners, new HashSet<string>(StringComparer.Ordinal)))
                {
                    Report(
                        problems,
                        element,
                        $"The xsl:character-map '{name}' references itself, directly or indirectly (XTSE1600).",
                        "XTSE1600"
                    );
                    ok = false;
                }
            }
        }

        return ok;
    }

    private static bool IsCircular(
        string start,
        string current,
        Dictionary<string, XPathNode> maps,
        HashSet<string> visited
    )
    {
        foreach (var reference in References(maps[current]))
        {
            if (reference == start)
            {
                return true;
            }

            if (maps.ContainsKey(reference) && visited.Add(reference) && IsCircular(start, reference, maps, visited))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> References(XPathNode element)
    {
        if (XsltElementReader.TryGetAttribute(element, Maps, out var list))
        {
            foreach (var token in list.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                // An unbound prefix is reported by the compile of the declaration.
                if (ExpandName(element, token) is { } name)
                {
                    yield return name;
                }
            }
        }
    }

    // XSLT 3.0, 26.1: the referenced maps come first, in the order of the attribute and depth-first, then the own characters in document
    // order; the last mapping of a character wins. A map that is referenced twice is considered at both places.
    private static void Expand(XPathNode element, Dictionary<string, XPathNode> maps, XdmMap[] characters)
    {
        foreach (var reference in References(element))
        {
            if (maps.TryGetValue(reference, out var used))
            {
                Expand(used, maps, characters);
            }
        }

        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            var node = new XPathNode(child);
            if (
                XsltElementReader.IsXslt(child, "output-character")
                && XsltElementReader.TryGetAttribute(node, "character", out var character)
                && XsltElementReader.TryGetAttribute(node, "string", out var replacement)
            )
            {
                characters[0] = Put(characters[0], character, XdmItem.FromString(replacement));
            }
        }
    }

    // XSLT 3.0, 26.2: per attribute the value of the highest import precedence; a conflict at that precedence is XTSE1560. The lists of
    // element names are the union of all declarations, the character maps are concatenated in the order of the declarations.
    private static bool TryMerge(
        List<XsltModuleDeclaration> list,
        Dictionary<string, XPathNode> characterMaps,
        IProblemSink problems,
        IModuleLoader? loader,
        CancellationToken cancellationToken,
        out XdmMap map
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var ok = true;
        // XSLT 3.0, 26.1: the parameters of a parameter-document are overridden by the attributes of the declarations.
        var documents = Put(XdmMap.Empty, "omit-xml-declaration", XdmItem.FromBoolean(false));
        foreach (var item in list)
        {
            if (!XsltElementReader.TryGetAttribute(item.Element, "parameter-document", out var href))
            {
                continue;
            }

            if (XsltParameterDocument.TryRead(item, href, loader, problems, cancellationToken, out var loaded))
            {
                documents = Overlay(documents, loaded);
            }
            else
            {
                ok = false;
            }
        }

        map = XdmMap.Empty;
        foreach (var attribute in Single)
        {
            if (!TryResolveValue(list, attribute, problems, out var value, out var ownerOk))
            {
                ok &= ownerOk;
                continue;
            }

            if (attribute == "method")
            {
                map = Put(map, "method", XdmItem.FromString(value.Trim()));
            }
            else if (attribute == "item-separator")
            {
                map = Put(map, "item-separator", XdmItem.FromString(value));
            }
            else if (
                attribute
                is "version"
                    or "doctype-public"
                    or "doctype-system"
                    or "standalone"
                    or "encoding"
                    or "normalization-form"
                    or "media-type"
                    or "json-node-output-method"
            )
            {
                map = Put(map, attribute, XdmItem.FromString(value.Trim()));
            }
            else if (attribute == "html-version")
            {
                // An xs:decimal; a value that is not one is left out, so the default HTML 5 applies.
                var version = XsdDecimal.Parse(value.AsSpan().Trim());
                if (version.Success)
                {
                    map = Put(map, attribute, XdmItem.FromDecimal(version.Value));
                }
            }
            else if (Array.IndexOf(Verbatim, attribute) >= 0)
            {
                map = Put(map, attribute, XdmItem.FromString(value));
            }
            else if (Array.IndexOf(Flags, attribute) >= 0)
            {
                map = Put(map, attribute, XdmItem.FromBoolean(value.Trim() is "yes" or "true" or "1"));
            }
        }

        var cdata = new List<XdmItem>();
        var suppressed = new List<XdmItem>();
        var names = new List<string>();
        foreach (var item in list)
        {
            if (XsltElementReader.TryGetAttribute(item.Element, Cdata, out var cdataList))
            {
                AddNames(cdata, item.Element, cdataList);
            }

            if (XsltElementReader.TryGetAttribute(item.Element, Suppress, out var suppressList))
            {
                AddNames(suppressed, item.Element, suppressList);
            }

            if (XsltElementReader.TryGetAttribute(item.Element, Maps, out var mapList))
            {
                foreach (var token in mapList.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                {
                    if (ExpandName(item.Element, token) is { } expanded)
                    {
                        if (characterMaps.ContainsKey(expanded))
                        {
                            names.Add(expanded);
                        }
                        else
                        {
                            Report(
                                problems,
                                item.Element,
                                $"The xsl:output declaration uses the undeclared character map '{expanded}' (XTSE1590).",
                                "XTSE1590"
                            );
                            ok = false;
                        }
                    }
                }
            }
        }

        if (cdata.Count > 0)
        {
            map = map.Put(XdmItem.FromString(Cdata), XdmSequence.Create(cdata.ToArray()));
        }

        if (suppressed.Count > 0)
        {
            map = map.Put(XdmItem.FromString(Suppress), XdmSequence.Create(suppressed.ToArray()));
        }

        if (ok && names.Count > 0)
        {
            var characters = new[] { XdmMap.Empty };
            foreach (var name in names)
            {
                Expand(characterMaps[name], characterMaps, characters);
            }

            if (characters[0].Entries().Length > 0)
            {
                map = map.Put(XdmItem.FromString(Maps), characters[0].ToSequence());
            }
        }

        map = Overlay(documents, map);
        return ok;
    }

    // The entries of the overlay replace those of the base; the lists of element names are the union and the character maps are merged,
    // a character of the overlay winning (XSLT 3.0, 26.1 and F&O 3.1, 16.6).
    private static XdmMap Overlay(XdmMap baseMap, XdmMap overlay)
    {
        var result = baseMap;
        foreach (var entry in overlay.Entries())
        {
            var value = entry.Value;
            if (
                entry.Key.TryGetString(out var name)
                && name is Cdata or Suppress or Maps
                && result.TryGet(entry.Key, out var current)
            )
            {
                value = name == Maps ? MergeCharacters(current, value) : Concatenate(current, value);
            }

            result = result.Put(entry.Key, value);
        }

        return result;
    }

    private static XdmSequence Concatenate(XdmSequence first, XdmSequence second)
    {
        var items = new List<XdmItem>();
        for (var i = 0; i < first.Count; i++)
        {
            items.Add(first[i]);
        }

        for (var i = 0; i < second.Count; i++)
        {
            items.Add(second[i]);
        }

        return XdmSequence.Create(items.ToArray());
    }

    private static XdmSequence MergeCharacters(XdmSequence first, XdmSequence second)
    {
        if (!XdmMap.TryRead(in first, out var characters) || !XdmMap.TryRead(in second, out var more))
        {
            return second;
        }

        var merged = characters!;
        foreach (var entry in more!.Entries())
        {
            merged = merged.Put(entry.Key, entry.Value);
        }

        return merged.ToSequence();
    }

    private static bool TryResolveValue(
        List<XsltModuleDeclaration> list,
        string attribute,
        IProblemSink problems,
        out string value,
        out bool ok
    )
    {
        value = string.Empty;
        ok = true;
        var best = -1;
        XsltModuleDeclaration? holder = null;
        foreach (var item in list)
        {
            if (!XsltElementReader.TryGetAttribute(item.Element, attribute, out var current))
            {
                continue;
            }

            if (holder is null || item.Precedence > best)
            {
                best = item.Precedence;
                holder = item;
                value = current;
            }
            else if (
                item.Precedence == best
                && (
                    Array.IndexOf(Verbatim, attribute) >= 0
                        ? !string.Equals(current, value, StringComparison.Ordinal)
                        : current.Trim() != value.Trim()
                )
            )
            {
                Report(
                    problems,
                    item.Element,
                    $"Two xsl:output declarations of one output definition and one import precedence give different values for {attribute} (XTSE1560).",
                    "XTSE1560"
                );
                ok = false;
            }
            else if (item.Precedence == best)
            {
                value = current;
            }
        }

        return holder is not null && ok;
    }

    private static void Report(IProblemSink problems, XPathNode element, string message, string constraint) =>
        XsltProblems.Report(problems, SchematronDiagnosticCodes.AttributeInvalid, message, element, constraint);

    private sealed class SingleNamespace(string uri) : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> name, out string? resolved)
        {
            resolved = name.SequenceEqual("p".AsSpan()) ? uri : null;
            return resolved is not null;
        }
    }

    // The xs:QName items of a whitespace-separated list of QNames on an xsl:output declaration; an unprefixed name is in no namespace.
    internal static void AddNames(List<XdmItem> names, XPathNode element, string list)
    {
        foreach (var token in list.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!XsltElementReader.TryParseQName(token, out var prefix, out var local))
            {
                continue;
            }

            var uri = string.Empty;
            if (prefix is not null && !XsltElementReader.TryResolvePrefix(element, prefix, out uri))
            {
                continue;
            }

            var parsed = XsdQName.Parse((uri.Length == 0 ? local : "p:" + local).AsSpan(), new SingleNamespace(uri));
            names.Add(XdmItem.FromQName(new XdmQName(parsed.Value, prefix)));
        }
    }

    private static XdmMap Put(XdmMap map, string key, XdmItem value) =>
        map.Put(XdmItem.FromString(key), XdmSequence.Create(value));
}
