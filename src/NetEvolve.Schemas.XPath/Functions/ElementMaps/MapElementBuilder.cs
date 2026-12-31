namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Construction;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Builds the element of <c>fn:map-to-element</c> from a map (Functions and Operators 4.0, "Converting maps to elements"). The layout
/// of a value is the first candidate layout that the value matches; every value that matches nothing, and every element that would
/// not be well formed, is FOJS0009.
/// </summary>
internal sealed class MapElementBuilder
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    private static readonly ElementPlan[] DefaultCandidates =
    [
        new(ElementLayout.Simple, null, null),
        new(ElementLayout.SimplePlus, null, null),
        new(ElementLayout.Record, null, null),
        new(ElementLayout.Mixed, null, null),
    ];

    private readonly ElementMapOptions _options;
    private readonly INamespaceContext _namespaces;
    private readonly XPathEvaluationContext _context;
    private readonly NodeConstructionSink _sink;

    // A value that is an array has the same answer for a name each time it is asked, so a failing candidate is not tried again.
    private readonly Dictionary<(XdmArray Array, string Name), bool> _matched = new(MemberComparer.Instance);

    internal MapElementBuilder(
        ElementMapOptions options,
        INamespaceContext namespaces,
        XPathEvaluationContext context,
        NodeConstructionSink sink
    )
    {
        _options = options;
        _namespaces = namespaces;
        _context = context;
        _sink = sink;
    }

    internal static XPathException Failure() => XPathErrors.Exception(XPathErrorCodes.FOJS0009);

    /// <summary>Builds the element of a single-entry map into the sink.</summary>
    /// <param name="map">The map.</param>
    /// <exception cref="XPathException">The map does not have the form of the draft (FOJS0009).</exception>
    internal void Build(XdmMap map)
    {
        if (map.Count != 1)
        {
            throw Failure();
        }

        var entry = map.Entries()[0];
        var name = Resolve(Key(in entry.Key), isAttribute: false, parentUri: null);
        BuildElement(in name, entry.Value);
    }

    // The name of an element or attribute: the namespace, the prefix that is kept, the local name, and the key of the plan.
    private readonly struct Name(string uri, string prefix, string local)
    {
        internal string Uri { get; } = uri;

        internal string Prefix { get; } = prefix;

        internal string Local { get; } = local;

        internal string PlanName => ElementNames.Expanded(Uri, Local);
    }

    private enum Role
    {
        Content,
        Comment,
        Instruction,
        Attribute,
        Element,
    }

    // ---- names --------------------------------------------------------------------------------------------------------------------

    private static string Key(in XdmItem key) => IsAtomic(in key) && Text(in key) is { } text ? text : throw Failure();

    private Name Resolve(string key, bool isAttribute, string? parentUri)
    {
        string local;
        var prefix = string.Empty;
        string uri;
        if (key.StartsWith("Q{", StringComparison.Ordinal))
        {
            var close = key.AsSpan().IndexOf('}');
            if (close < 0 || key.AsSpan(2, close - 2).IndexOf('{') >= 0)
            {
                throw Failure();
            }

            uri = key.Substring(2, close - 2);
            local = key.Substring(close + 1);
        }
        else
        {
            var colon = key.AsSpan().IndexOf(':');

            // The escape of a name turns a colon into an escape sequence, so it separates a prefix only where the forward direction writes
            // one: in the lexical format, and for the prefix xml.
            if (
                colon >= 0
                && (
                    !_options.EscapeNames
                    || _options.NameFormat == NameFormat.Lexical
                    || string.Equals(key.Substring(0, colon), "xml", StringComparison.Ordinal)
                )
            )
            {
                prefix = key.Substring(0, colon);
                uri = Prefix(prefix);
                local = key.Substring(colon + 1);
            }
            else
            {
                local = key;
                uri =
                    isAttribute || _options.NameFormat != NameFormat.Default ? string.Empty : parentUri ?? string.Empty;
            }
        }

        if (_options.EscapeNames)
        {
            local = ElementNames.Encode(local);
        }

        if (!XmlNames.IsNCName(local.AsSpan()) || (prefix.Length > 0 && !XmlNames.IsNCName(prefix.AsSpan())))
        {
            throw Failure();
        }

        if (uri == XmlnsNamespace || string.Equals(prefix, "xmlns", StringComparison.Ordinal))
        {
            throw Failure();
        }

        if (isAttribute && prefix.Length == 0 && uri.Length == 0 && local == "xmlns")
        {
            throw Failure();
        }

        return new Name(uri, prefix, local);
    }

    private string Prefix(string prefix) =>
        prefix == "xml" ? ElementNames.XmlNamespace
        : _namespaces.TryResolvePrefix(prefix.AsSpan(), out var uri) && uri is not null && uri.Length > 0 ? uri
        : throw Failure();

    private XmlName XmlNameOf(in Name name) =>
        _sink.Names.Intern(name.Prefix.AsSpan(), name.Local.AsSpan(), name.Uri.AsSpan());

    // ---- roles of keys ------------------------------------------------------------------------------------------------------------

    // The key of the content in a map, and the marker of its attributes.
    private (string? Content, string Marker) Roles(XdmMap map, bool member)
    {
        string? content = null;
        var entries = map.Entries();
        if (member)
        {
            content = map.TryGet(XdmItem.FromString(_options.ContentKey), out _) ? _options.ContentKey : null;
        }
        else
        {
            var best = -1;
            for (var i = 0; i < entries.Length; i++)
            {
                if (
                    IsAtomic(in entries[i].Key)
                    && Text(in entries[i].Key) is { } key
                    && key.EndsWith(_options.ContentKey, StringComparison.Ordinal)
                )
                {
                    var hashes = key.Length - _options.ContentKey.Length;
                    if (hashes > best && OnlyHashes(key, hashes))
                    {
                        best = hashes;
                        content = key;
                    }
                }
            }
        }

        var marker = _options.AttributeMarker;
        if (marker.Length == 0 || marker[0] != '@')
        {
            for (var i = 0; i < entries.Length; i++)
            {
                if (
                    IsAtomic(in entries[i].Key)
                    && Text(in entries[i].Key) is { } key
                    && key.Length > 0
                    && key[0] == '@'
                    && !string.Equals(key, content, StringComparison.Ordinal)
                )
                {
                    marker = "@";
                    break;
                }
            }
        }

        return (content, marker);
    }

    private static bool OnlyHashes(string key, int count)
    {
        for (var i = 0; i < count; i++)
        {
            if (key[i] != '#')
            {
                return false;
            }
        }

        return true;
    }

    private static Role RoleOf(string key, string? content, string marker, bool member, out string name)
    {
        name = key;
        if (string.Equals(key, content, StringComparison.Ordinal))
        {
            return Role.Content;
        }

        if (member && key == "#comment")
        {
            return Role.Comment;
        }

        if (member && key == "#processing-instruction")
        {
            return Role.Instruction;
        }

        if (key.StartsWith(marker, StringComparison.Ordinal))
        {
            name = key.Substring(marker.Length);
            return Role.Attribute;
        }

        return Role.Element;
    }

    // ---- matching -----------------------------------------------------------------------------------------------------------------

    // The candidate layouts of an element name: the plan entry and the fallback, as far as they exist and are not ignored.
    private ElementPlan[] Candidates(string planName)
    {
        ElementPlan? entry = null;
        if (
            _options.TryGetElement(planName, out var found)
            && found.Layout is not (ElementLayout.DeepSkip or ElementLayout.Error)
        )
        {
            entry = found;
        }

        var fallback = _options.Fallback;
        if (fallback is not null && fallback.Layout is ElementLayout.DeepSkip or ElementLayout.Error)
        {
            fallback = null;
        }

        if (entry is null && fallback is null)
        {
            return DefaultCandidates;
        }

        if (entry is not null && fallback is not null)
        {
            return
                entry.Layout == fallback.Layout && string.Equals(entry.Child, fallback.Child, StringComparison.Ordinal)
                ? [entry]
                : [entry, fallback];
        }

        return [entry ?? fallback!];
    }

    private ElementPlan Select(string planName, in XdmSequence value)
    {
        var candidates = Candidates(planName);
        for (var i = 0; i < candidates.Length; i++)
        {
            if (Matches(candidates[i], planName, in value))
            {
                return candidates[i];
            }
        }

        throw Failure();
    }

    private bool MatchesName(string planName, in XdmSequence value)
    {
        // Only a value that nests arrays can make the match expensive; the answer for such a value is kept.
        if (!TryArray(in value, out var array) || array is null)
        {
            return AnyMatches(planName, in value);
        }

        if (!_matched.TryGetValue((array, planName), out var matches))
        {
            _matched[(array, planName)] = matches = AnyMatches(planName, in value);
        }

        return matches;
    }

    private bool AnyMatches(string planName, in XdmSequence value)
    {
        var candidates = Candidates(planName);
        for (var i = 0; i < candidates.Length; i++)
        {
            if (Matches(candidates[i], planName, in value))
            {
                return true;
            }
        }

        return false;
    }

    private bool Matches(ElementPlan plan, string planName, in XdmSequence value)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        _context.Charge(1);
        if (IsNil(in value))
        {
            return true;
        }

        switch (plan.Layout)
        {
            case ElementLayout.Empty:
                return value.IsEmpty || (value.Count == 1 && IsText(value[0]) && Text(value[0])!.Length == 0);
            case ElementLayout.Simple:
                return value.IsEmpty || (value.Count == 1 && IsAtomic(value[0]));
            case ElementLayout.Xml:
                return value.IsEmpty || (value.Count == 1 && IsText(value[0]));
            case ElementLayout.Mixed:
            case ElementLayout.Sequence:
            case ElementLayout.List:
                if (!TryArray(in value, out var array))
                {
                    return false;
                }

                for (var i = 0; i < array!.Size; i++)
                {
                    var member = array[i];
                    var ok = plan.Layout switch
                    {
                        ElementLayout.List => MatchesName(plan.Child!, in member),
                        ElementLayout.Sequence => TryEntry(in member, out _),
                        _ => member.IsEmpty || (member.Count == 1 && IsText(member[0])) || TryEntry(in member, out _),
                    };
                    if (!ok)
                    {
                        return false;
                    }
                }

                return true;
            default:
                return MatchesMap(plan, planName, in value);
        }
    }

    // The layouts of a map: record, empty-plus, simple-plus, and list-plus.
    private bool MatchesMap(ElementPlan plan, string planName, in XdmSequence value)
    {
        if (!XdmMap.TryRead(in value, out var map))
        {
            return false;
        }

        var (content, marker) = Roles(map!, member: false);
        var entries = map!.Entries();
        var hasContent = false;
        var elementKeys = 0;
        var childKeyFits = true;
        for (var i = 0; i < entries.Length; i++)
        {
            var key = Key(in entries[i].Key);
            var role = RoleOf(key, content, marker, false, out _);
            if (role == Role.Content)
            {
                hasContent = true;
                if (plan.Layout != ElementLayout.SimplePlus && !IsNil(entries[i].Value))
                {
                    return false;
                }
            }
            else if (role == Role.Element)
            {
                elementKeys++;
                if (plan.Layout == ElementLayout.ListPlus)
                {
                    childKeyFits &= TryArray(entries[i].Value, out _) && ChildName(key, planName) == plan.Child;
                }
            }
        }

        return plan.Layout switch
        {
            ElementLayout.EmptyPlus => elementKeys == 0,
            ElementLayout.SimplePlus => hasContent && elementKeys == 0,
            ElementLayout.ListPlus => elementKeys <= 1 && childKeyFits,
            _ => true,
        };
    }

    // The plan name that the key of an element decodes to, or null when it is no name.
    private string? ChildName(string key, string planName)
    {
        try
        {
            return Resolve(key, isAttribute: false, UriOf(planName)).PlanName;
        }
        catch (XPathException)
        {
            return null;
        }
    }

    // The name of the children of a list: the plan has the name of the element itself, not a key.
    private static Name PlanChild(string planName)
    {
        var uri = UriOf(planName);
        return new Name(uri, string.Empty, uri.Length == 0 ? planName : planName.Substring(uri.Length + 3));
    }

    private static string UriOf(string planName)
    {
        if (!planName.StartsWith("Q{", StringComparison.Ordinal))
        {
            return string.Empty;
        }

        var close = planName.AsSpan().IndexOf('}');
        return planName.Substring(2, close - 2);
    }

    // ---- building -----------------------------------------------------------------------------------------------------------------

    private void BuildElement(in Name name, in XdmSequence value)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        _context.Charge(1);
        if (IsNil(in value))
        {
            _sink.StartElement(XmlNameOf(in name));
            Nilled();
            _sink.EndElement();
            return;
        }

        var plan = Select(name.PlanName, in value);
        if (plan.Layout == ElementLayout.Xml)
        {
            _sink.Item(XdmItem.FromNode(Parsed(value.IsEmpty ? string.Empty : Text(value[0])!)));
            return;
        }

        _sink.StartElement(XmlNameOf(in name));
        switch (plan.Layout)
        {
            case ElementLayout.Empty:
                break;
            case ElementLayout.Simple:
                AddText(in value);
                break;
            case ElementLayout.List:
                var list = Array(in value);
                for (var i = 0; i < list.Size; i++)
                {
                    BuildElement(PlanChild(plan.Child!), list[i]);
                }

                break;
            case ElementLayout.Mixed:
            case ElementLayout.Sequence:
                Members(Array(in value), name.Uri);
                break;
            default:
                Record(plan, in name, in value);
                break;
        }

        _sink.EndElement();
    }

    private void Record(ElementPlan plan, in Name name, in XdmSequence value)
    {
        _ = XdmMap.TryRead(in value, out var map);
        var (content, marker) = Roles(map!, member: false);
        var entries = map!.Entries();

        // The position of an attribute among the other entries does not matter in the tree: the attributes come first.
        for (var i = 0; i < entries.Length; i++)
        {
            var key = Key(in entries[i].Key);
            var role = RoleOf(key, content, marker, false, out var attribute);
            if (role == Role.Attribute)
            {
                AddAttribute(attribute, in entries[i].Value);
            }
            else if (role == Role.Content && IsNil(entries[i].Value))
            {
                Nilled();
            }
        }

        for (var i = 0; i < entries.Length; i++)
        {
            var key = Key(in entries[i].Key);
            var role = RoleOf(key, content, marker, false, out _);
            if (role == Role.Content && !IsNil(entries[i].Value))
            {
                AddText(entries[i].Value);
            }
            else if (role == Role.Element)
            {
                Child(key, entries[i].Value, name.Uri, plan);
            }
        }
    }

    // An element key: one child per member of an array whose members all match the name, and one child otherwise.
    private void Child(string key, in XdmSequence value, string parentUri, ElementPlan plan)
    {
        var name = Resolve(key, isAttribute: false, parentUri);
        if (plan.Layout == ElementLayout.ListPlus)
        {
            var list = Array(in value);
            for (var i = 0; i < list.Size; i++)
            {
                BuildElement(in name, list[i]);
            }

            return;
        }

        if (TryArray(in value, out var array) && array!.Size > 0)
        {
            var all = true;
            for (var i = 0; all && i < array.Size; i++)
            {
                all = MatchesName(name.PlanName, array[i]);
            }

            if (all)
            {
                for (var i = 0; i < array.Size; i++)
                {
                    BuildElement(in name, array[i]);
                }

                return;
            }
        }

        BuildElement(in name, in value);
    }

    // The members of an array of the layouts mixed and sequence.
    private void Members(XdmArray array, string uri)
    {
        var other = false;
        var text = false;
        for (var i = 0; i < array.Size; i++)
        {
            var member = array[i];
            if (member.IsEmpty || (member.Count == 1 && IsText(member[0])))
            {
                if (text)
                {
                    throw Failure();
                }

                text = other = true;
                AddText(in member);
                continue;
            }

            if (!TryEntry(in member, out var entry))
            {
                throw Failure();
            }

            _ = XdmMap.TryRead(in member, out var map);
            var (content, marker) = Roles(map!, member: true);
            var key = Key(in entry.Key);
            switch (RoleOf(key, content, marker, true, out var attribute))
            {
                case Role.Attribute:
                    if (other)
                    {
                        throw Failure();
                    }

                    AddAttribute(attribute, entry.Value);
                    break;
                case Role.Content:
                    if (other || !IsNil(entry.Value))
                    {
                        throw Failure();
                    }

                    Nilled();
                    other = true;
                    text = false;
                    break;
                case Role.Comment:
                    _sink.Comment(Clean(Atom(entry.Value)));
                    other = true;
                    text = false;
                    break;
                case Role.Instruction:
                    Instruction(entry.Value);
                    other = true;
                    text = false;
                    break;
                default:
                    BuildElement(Resolve(key, false, uri), entry.Value);
                    other = true;
                    text = false;
                    break;
            }
        }
    }

    private void Instruction(in XdmSequence value)
    {
        if (
            !XdmMap.TryRead(in value, out var map)
            || !map!.TryGet(XdmItem.FromString("#target"), out var target)
            || !map.TryGet(XdmItem.FromString("#data"), out var data)
        )
        {
            throw Failure();
        }

        _sink.ProcessingInstruction(Atom(target), Clean(Atom(data)));
    }

    private void AddAttribute(string key, in XdmSequence value)
    {
        if (IsNil(in value))
        {
            throw Failure();
        }

        _sink.Attribute(XmlNameOf(Resolve(key, isAttribute: true, parentUri: null)), Clean(Atom(value)));
    }

    private void AddText(in XdmSequence value)
    {
        var text = Clean(Atom(value));
        if (text.Length > 0)
        {
            _sink.Text(text);
        }
    }

    private void Nilled() =>
        _sink.Attribute(_sink.Names.Intern("xsi".AsSpan(), "nil".AsSpan(), ElementNames.XsiNamespace.AsSpan()), "true");

    // The element of a string, parsed as fn:parse-xml with the default options does: a document that needs an external subset or an
    // external entity is refused, and no resolver is asked.
    private static XPathNode Parsed(string text)
    {
        var gate = new ExternalAccessGate(null, XPathDocumentLoadOptions.Default, false, static () => false);
        XmlDocumentTree tree;
        try
        {
            tree = XmlDocumentLoader.LoadFromMemoryWithBaseUri(
                text.AsMemory(),
                XmlReaderOptions.Default.WithDtdProcessing(true).WithExternalAccess(ExternalAccessGate.Access(gate)),
                null
            );
        }
        catch (XmlParseException)
        {
            throw Failure();
        }

        if (gate.Refused)
        {
            throw Failure();
        }

        XPathNode element = default;
        for (var child = new XPathNode(tree.Document).FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            if (child.Kind != XdmNodeKind.Element || !element.IsEmpty())
            {
                throw Failure();
            }

            element = child;
        }

        return element.IsEmpty() ? throw Failure() : element;
    }

    // ---- values -------------------------------------------------------------------------------------------------------------------

    private static bool IsAtomic(in XdmItem item) =>
        item.Kind is not (XdmItemKind.None or XdmItemKind.Node or XdmItemKind.Function or XdmItemKind.JNode);

    private static bool IsText(in XdmItem item) =>
        item.Kind is XdmItemKind.XsString or XdmItemKind.UntypedAtomic or XdmItemKind.AnyUri;

    // The nilled marker: the value xs:QName('fn:null').
    private static bool IsNil(in XdmSequence value) =>
        value.Count == 1
        && value[0].Kind == XdmItemKind.QName
        && value[0].TryGetQName(out var name)
        && name!.Name.NamespaceName == FunctionNamespace
        && name.Name.LocalName == "null";

    private static string? Text(in XdmItem item)
    {
        string? text;
        if (item.Kind == XdmItemKind.XsString)
        {
            _ = item.TryGetString(out text);
        }
        else if (item.Kind == XdmItemKind.UntypedAtomic)
        {
            _ = item.TryGetUntypedAtomic(out text);
        }
        else if (
            CastingCatalog.Default.Table.TryCast(in item, XdmTypeId.XsString, out var cast) == CastStatus.Ok
            && cast.TryGetString(out text)
        ) { }
        else
        {
            return null;
        }

        return text;
    }

    // The string of an empty sequence or of a single atomic item, as the content of an attribute or text node.
    private static string Atom(in XdmSequence value)
    {
        if (value.IsEmpty)
        {
            return string.Empty;
        }

        return value.Count == 1 && IsAtomic(value[0]) && Text(value[0]) is { } text ? text : throw Failure();
    }

    private static bool TryArray(in XdmSequence value, out XdmArray? array)
    {
        array = null;
        return value.Count == 1 && XdmArray.TryGet(value[0], out array);
    }

    private static XdmArray Array(in XdmSequence value) => TryArray(in value, out var array) ? array! : throw Failure();

    // A single-entry map.
    private static bool TryEntry(in XdmSequence member, out HamtEntry entry)
    {
        entry = default;
        if (!XdmMap.TryRead(in member, out var map) || map!.Count != 1)
        {
            return false;
        }

        entry = map.Entries()[0];
        return true;
    }

    // A character that XML 1.1 does not allow is replaced by U+FFFD.
    private static string Clean(string text)
    {
        StringBuilder? clean = null;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var valid =
                char.IsHighSurrogate(c) ? i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])
                : char.IsLowSurrogate(c) ? i > 0 && char.IsHighSurrogate(text[i - 1])
                : c is not ('\0' or '\uFFFE' or '\uFFFF');
            if (!valid && clean is null)
            {
                clean = new StringBuilder(text, 0, i, text.Length);
            }

            _ = clean?.Append(valid ? c : '\uFFFD');
        }

        return clean?.ToString() ?? text;
    }

    private sealed class MemberComparer : IEqualityComparer<(XdmArray Array, string Name)>
    {
        internal static readonly MemberComparer Instance = new();

        public bool Equals((XdmArray Array, string Name) x, (XdmArray Array, string Name) y) =>
            ReferenceEquals(x.Array, y.Array) && string.Equals(x.Name, y.Name, StringComparison.Ordinal);

        public int GetHashCode((XdmArray Array, string Name) obj) =>
            (RuntimeHelpers.GetHashCode(obj.Array) * 397) ^ StringComparer.Ordinal.GetHashCode(obj.Name);
    }
}
