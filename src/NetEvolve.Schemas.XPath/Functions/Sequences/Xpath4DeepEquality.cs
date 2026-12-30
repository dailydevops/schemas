namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Functions.QNames;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The rules of <c>fn:deep-equal</c> of Functions and Operators 4.0 (qt4cg/qtspecs commit f0c99407). Atomic items compare as
/// <c>fn:compare</c> does, nodes by their significant children, and function items other than maps and arrays by recognizable
/// equivalence. Items of different kinds are unequal, never an error.
/// </summary>
/// <remarks>
/// Trees are walked with an explicit stack, so their depth costs no frames; only unordered elements, maps, and arrays recurse, and the
/// depth limit bounds them.
/// </remarks>
internal sealed class Xpath4DeepEquality
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    private readonly XPathEvaluationContext _context;
    private readonly DeepEqualOptions _options;

    /// <summary>Initializes a new instance of the <see cref="Xpath4DeepEquality"/> class.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="options">The options of the call.</param>
    internal Xpath4DeepEquality(XPathEvaluationContext context, DeepEqualOptions options)
    {
        _context = context;
        _options = options;
    }

    /// <summary>Determines whether two items are deep-equal with the default options, as the functions that build on <c>fn:deep-equal#2</c> need it.</summary>
    /// <param name="first">The first item.</param>
    /// <param name="second">The second item.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="collation">The collation that compares the strings.</param>
    /// <returns><see langword="true"/> when the items are deep-equal.</returns>
    internal static bool ItemsEqual(
        in XdmItem first,
        in XdmItem second,
        XPathEvaluationContext context,
        XPathCollation collation
    ) => new Xpath4DeepEquality(context, DeepEqualOptions.Default(collation)).Items(in first, in second, 1);

    /// <summary>Compares the two arguments of a call, the only level at which the option <c>ordered</c> applies.</summary>
    /// <param name="first">The first sequence.</param>
    /// <param name="second">The second sequence.</param>
    /// <returns><see langword="true"/> when the sequences are deep-equal.</returns>
    internal bool TopLevel(in XdmSequence first, in XdmSequence second)
    {
        if (_options.Ordered || first.Count != second.Count)
        {
            return Sequences(in first, in second, 1);
        }

        return Permutation(in first, in second);
    }

    // Each item of the first sequence takes one item of the second that no other item has taken; the lengths are equal.
    // ponytail: greedy and quadratic at worst; an items-equal that is not transitive would need bipartite matching.
    private bool Permutation(in XdmSequence items, in XdmSequence others)
    {
        var count = others.Count;
        var taken = new bool[count];
        var free = 0;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var found = false;

            // The item at the same distance from either end is tried first, so equal and reversed sequences take one pass.
            for (var j = -2; j < count - free && !found; j++)
            {
                var index =
                    j == -2 ? i
                    : j == -1 ? count - 1 - i
                    : free + j;
                if (!taken[index] && Items(in item, others[index], 1))
                {
                    taken[index] = found = true;
                }
            }

            if (!found)
            {
                return false;
            }

            while (free < count && taken[free])
            {
                free++;
            }
        }

        return true;
    }

    private bool Sequences(in XdmSequence first, in XdmSequence second, int depth)
    {
        _context.Limits.ThrowIfTooDeep(depth, NoLocation);
        var count = first.Count;
        if (count != second.Count)
        {
            return false;
        }

        for (var i = 0; i < count; i++)
        {
            if (!Items(first[i], second[i], depth))
            {
                return false;
            }
        }

        return true;
    }

    private bool Items(in XdmItem first, in XdmItem second, int depth)
    {
        _context.Charge(1);
        if (first.TryGetNode(out var a) && second.TryGetNode(out var b))
        {
            // The node walk asks items-equal itself, once for every pair of nodes it reaches.
            return Nodes(a, b, depth);
        }

        if (UserVerdict(in first, in second) is { } verdict)
        {
            return verdict;
        }

        if (first.IsNode || second.IsNode)
        {
            return false;
        }

        if (first.IsJNode || second.IsJNode)
        {
            // Two JNodes are deep-equal when their values are; jparent and jkey take no part.
            return first.TryGetJNode(out var left)
                && second.TryGetJNode(out var right)
                && Sequences(left.Value, right.Value, depth + 1);
        }

        if (first.TryGetFunction(out var function))
        {
            return second.TryGetFunction(out var other) && Functions(function!, other!, depth);
        }

        return !second.TryGetFunction(out _) && Atomics(in first, in second);
    }

    private bool? UserVerdict(in XdmItem first, in XdmItem second)
    {
        if (_options.ItemsEqual is not { } function)
        {
            return null;
        }

        var result = FunctionConversion.Convert(
            Callbacks.Call(function, _context, [XdmSequence.Create(first), XdmSequence.Create(second)]),
            new XPathParameterType(XPathItemType.Boolean, Occurrence.ZeroOrOne),
            _context.Annotations,
            _context.Limits,
            _context
        );
        if (result.IsEmpty)
        {
            return null;
        }

        return result[0].TryGetBoolean(out var equal) && equal;
    }

    private bool Functions(XdmFunction first, XdmFunction second, int depth)
    {
        switch (first)
        {
            case XdmArray left:
                if (second is not XdmArray right || left.Size != right.Size)
                {
                    return false;
                }

                for (var i = 0; i < left.Size; i++)
                {
                    if (!Sequences(left[i], right[i], depth + 1))
                    {
                        return false;
                    }
                }

                return true;
            case XdmMap map:
                return second is XdmMap otherMap && Maps(map, otherMap, depth);
            default:
                return second is not (XdmArray or XdmMap)
                    && FunctionEquivalence.Equivalent(first, second, _context, depth);
        }
    }

    private bool Maps(XdmMap first, XdmMap second, int depth)
    {
        var entries = Significant(first);
        var others = Significant(second);
        if (entries.Length != others.Length)
        {
            return false;
        }

        for (var i = 0; i < entries.Length; i++)
        {
            if (
                (_options.MapOrder && !MapKeys.SameKey(entries[i].Key, others[i].Key))
                || !second.TryGet(entries[i].Key, out var value)
                || (_options.IgnoreEmptyEntries && value.IsEmpty)
                || !Sequences(entries[i].Value, value, depth + 1)
            )
            {
                return false;
            }
        }

        return true;
    }

    private HamtEntry[] Significant(XdmMap map)
    {
        var entries = map.Entries();
        if (!_options.IgnoreEmptyEntries)
        {
            return entries;
        }

        var count = 0;
        for (var i = 0; i < entries.Length; i++)
        {
            if (!entries[i].Value.IsEmpty)
            {
                entries[count++] = entries[i];
            }
        }

        Array.Resize(ref entries, count);
        return entries;
    }

    private bool Atomics(in XdmItem first, in XdmItem second)
    {
        if (_options.TypeAnnotations && first.TypeId != second.TypeId)
        {
            return false;
        }

        if (Xpath4Comparison.TryGetText(in first, out var text))
        {
            return Xpath4Comparison.TryGetText(in second, out var other) && Strings(text, other);
        }

        return Xpath4Comparison.TryCompare(in first, in second, _context, _options.Collation, out var order)
            && order == 0
            && (!_options.NamespacePrefixes || SamePrefix(in first, in second))
            && (!_options.Timezones || Timezone(in first) == Timezone(in second));
    }

    private static bool SamePrefix(in XdmItem first, in XdmItem second) =>
        !first.TryGetQName(out var a)
        || !second.TryGetQName(out var b)
        || string.Equals(a!.Prefix ?? string.Empty, b!.Prefix ?? string.Empty, StringComparison.Ordinal);

    // The timezone of a date or time value; null for a value without one and for every other value.
    private static int? Timezone(in XdmItem item)
    {
        if (item.Kind is < XdmItemKind.DateTime or > XdmItemKind.GMonth)
        {
            return null;
        }

        if (item.IsBeyondCap)
        {
            _ = item.TryGetBigTemporal(out var big);
            return big.TimezoneOffsetMinutes;
        }

        _ = item.TryGetTemporal(out var value);
        return value.TimezoneOffsetMinutes;
    }

    // The function equal-strings of the draft.
    private bool Strings(string first, string second)
    {
        if (_options.NormalizeWhitespace)
        {
            first = NormalizeSpaceFunction.Collapse(first, _context.Limits);
            second = NormalizeSpaceFunction.Collapse(second, _context.Limits);
        }

        if (_options.NormalizationForm is { } form)
        {
            first = UnicodeNormalization.Normalize(first, form, _context.Limits);
            second = UnicodeNormalization.Normalize(second, form, _context.Limits);
        }

        return ReferenceEquals(_options.Collation, CodepointCollation.Instance)
            ? string.Equals(first, second, StringComparison.Ordinal)
            : _options.Collation.AreEqual(first, second);
    }

    private bool Nodes(in XPathNode first, in XPathNode second, int depth)
    {
        _context.Limits.ThrowIfTooDeep(depth, NoLocation);
        var pending = new Stack<(Child First, Child Second)>();
        pending.Push((new Child(first, null), new Child(second, null)));
        while (pending.Count > 0)
        {
            var (a, b) = pending.Pop();
            _context.Charge(1);
            if (UserVerdict(XdmItem.FromNode(a.Node), XdmItem.FromNode(b.Node)) is { } verdict)
            {
                if (!verdict)
                {
                    return false;
                }
            }
            else if (!Node(in a, in b, pending, depth))
            {
                return false;
            }
        }

        return true;
    }

    // The two nodes themselves; the pairs of children that remain to be compared go on the stack.
    private bool Node(in Child first, in Child second, Stack<(Child, Child)> pending, int depth)
    {
        var a = first.Node;
        var b = second.Node;
        if (a.Kind != b.Kind || (_options.BaseUri && !SameBaseUri(in a, in b)))
        {
            return false;
        }

        switch (a.Kind)
        {
            case XdmNodeKind.Document:
                return Children(in a, in b, unordered: false, pending, depth);
            case XdmNodeKind.Element:
                return Element(in a, in b, pending, depth);
            case XdmNodeKind.Attribute:
                return Attribute(in a, in b, depth);
            case XdmNodeKind.Text:
                return Strings(first.Text ?? a.StringValue(), second.Text ?? b.StringValue());
            case XdmNodeKind.Comment:
                return Strings(a.StringValue(), b.StringValue());
            case XdmNodeKind.ProcessingInstruction:
                return NodeEquality.NameEquals(in a, in b) && Strings(a.StringValue(), b.StringValue());
            default:
                return NodeEquality.NameEquals(in a, in b)
                    && string.Equals(a.StringValue(), b.StringValue(), StringComparison.Ordinal);
        }
    }

    private bool Element(in XPathNode a, in XPathNode b, Stack<(Child, Child)> pending, int depth)
    {
        if (!NodeEquality.NameEquals(in a, in b) || !Properties(in a, in b) || !Attributes(in a, in b, depth))
        {
            return false;
        }

        if (
            (_options.InScopeNamespaces && !SameNamespaces(in a, in b))
            || (_options.NilledProperty && _context.Annotations.IsNilled(in a) != _context.Annotations.IsNilled(in b))
        )
        {
            return false;
        }

        var simple = TrySimpleContent(in a, out var values);
        var otherSimple = TrySimpleContent(in b, out var others);
        if (simple && otherSimple)
        {
            return _options.TypedValues
                ? Sequences(in values, in others, depth + 1)
                : Strings(a.StringValue(), b.StringValue());
        }

        // With type-variety an element of simple content never equals one of complex content; without it both compare their children.
        return (simple == otherSimple || !_options.TypeVariety)
            && Children(in a, in b, IsUnordered(in a), pending, depth);
    }

    private bool Attribute(in XPathNode a, in XPathNode b, int depth)
    {
        if (!NodeEquality.NameEquals(in a, in b) || !Properties(in a, in b))
        {
            return false;
        }

        var annotations = _context.Annotations;
        return
            _options.TypedValues
            && annotations.TryGetTypedValues(in a, out var values)
            && annotations.TryGetTypedValues(in b, out var others)
            ? Sequences(in values, in others, depth + 1)
            : Strings(a.StringValue(), b.StringValue());
    }

    // The properties that an element and an attribute share.
    private bool Properties(in XPathNode a, in XPathNode b)
    {
        var annotations = _context.Annotations;
        return (!_options.NamespacePrefixes || string.Equals(Prefix(in a), Prefix(in b), StringComparison.Ordinal))
            && (!_options.TypeAnnotations || annotations.GetTypeAnnotation(in a) == annotations.GetTypeAnnotation(in b))
            && (!_options.IdProperty || IsId(in a) == IsId(in b))
            && (!_options.IdRefsProperty || IsIdRefs(in a) == IsIdRefs(in b));
    }

    private static string Prefix(in XPathNode node) => node.Tree!.Names.GetString(node.Name().Prefix);

    private bool IsId(in XPathNode node) =>
        node.Node.AttributeType == DtdAttributeType.Id || ElementIdIndex.IsId(in node, _context.Annotations);

    private bool IsIdRefs(in XPathNode node) =>
        node.Node.AttributeType is DtdAttributeType.IdRef or DtdAttributeType.IdRefs
        || ElementIdIndex.IsIdRefs(in node, _context.Annotations);

    private bool Attributes(in XPathNode a, in XPathNode b, int depth)
    {
        var count = 0;
        for (var attribute = b.FirstAttribute(); !attribute.IsEmpty(); attribute = attribute.NextAttribute())
        {
            count++;
        }

        for (var attribute = a.FirstAttribute(); !attribute.IsEmpty(); attribute = attribute.NextAttribute())
        {
            var other = b.FirstAttribute();
            while (!other.IsEmpty() && !NodeEquality.NameEquals(in attribute, in other))
            {
                other = other.NextAttribute();
            }

            if (other.IsEmpty() || !Nodes(in attribute, in other, depth + 1))
            {
                return false;
            }

            count--;
        }

        return count == 0;
    }

    private static bool SameBaseUri(in XPathNode a, in XPathNode b) =>
        string.Equals(a.BaseUri()?.OriginalString, b.BaseUri()?.OriginalString, StringComparison.Ordinal);

    private static bool SameNamespaces(in XPathNode a, in XPathNode b)
    {
        var prefixes = QNames.InScopeNamespaces.Prefixes(in a);
        if (prefixes.Count != QNames.InScopeNamespaces.Prefixes(in b).Count)
        {
            return false;
        }

        for (var i = 0; i < prefixes.Count; i++)
        {
            _ = prefixes[i].TryGetString(out var prefix);
            _ = QNames.InScopeNamespaces.TryResolve(in a, prefix.AsSpan(), out var name);
            if (
                !QNames.InScopeNamespaces.TryResolve(in b, prefix.AsSpan(), out var other)
                || !string.Equals(name, other, StringComparison.Ordinal)
            )
            {
                return false;
            }
        }

        return true;
    }

    // Simple content: a validated element with a typed value that is not the untyped one of mixed content, and no element children.
    private bool TrySimpleContent(in XPathNode element, out XdmSequence values)
    {
        if (
            !_context.Annotations.TryGetTypedValues(in element, out values)
            || (values.Count > 0 && values[0].Kind == XdmItemKind.UntypedAtomic)
        )
        {
            return false;
        }

        for (var child = element.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            if (child.Kind == XdmNodeKind.Element)
            {
                return false;
            }
        }

        return true;
    }

    private bool IsUnordered(in XPathNode element)
    {
        if (_options.UnorderedElements is not { Count: > 0 } names)
        {
            return false;
        }

        var name = element.Name();
        var table = element.Tree!.Names;
        var local = table.GetString(name.Local);
        var namespaceName = table.GetString(name.NamespaceUri);
        foreach (var candidate in names)
        {
            if (
                string.Equals(candidate.LocalName, local, StringComparison.Ordinal)
                && string.Equals(candidate.NamespaceName ?? string.Empty, namespaceName, StringComparison.Ordinal)
            )
            {
                return true;
            }
        }

        return false;
    }

    private bool Children(in XPathNode a, in XPathNode b, bool unordered, Stack<(Child, Child)> pending, int depth)
    {
        var first = SignificantChildren(in a);
        var second = SignificantChildren(in b);
        if (first.Count != second.Count)
        {
            return false;
        }

        if (!unordered)
        {
            for (var i = first.Count - 1; i >= 0; i--)
            {
                pending.Push((first[i], second[i]));
            }

            return true;
        }

        // ponytail: greedy matching, quadratic in the number of children; an items-equal that is not transitive would need bipartite matching.
        for (var i = 0; i < first.Count; i++)
        {
            var match = 0;
            while (match < second.Count && !Matches(first[i], second[match], depth + 1))
            {
                match++;
            }

            if (match == second.Count)
            {
                return false;
            }

            second.RemoveAt(match);
        }

        return true;
    }

    private bool Matches(in Child first, in Child second, int depth)
    {
        _context.Limits.ThrowIfTooDeep(depth, NoLocation);
        _context.Charge(1);
        if (UserVerdict(XdmItem.FromNode(first.Node), XdmItem.FromNode(second.Node)) is { } verdict)
        {
            return verdict;
        }

        var pending = new Stack<(Child, Child)>();
        if (!Node(in first, in second, pending, depth))
        {
            return false;
        }

        while (pending.Count > 0)
        {
            var (a, b) = pending.Pop();
            if (!Matches(in a, in b, depth + 1))
            {
                return false;
            }
        }

        return true;
    }

    // The children that count: comments and processing instructions only when asked for, adjacent text merged, and then
    // whitespace-only text dropped when whitespace is stripped and xml:space does not preserve it.
    // ponytail: items-equal sees the first text node of a merged run, as no node holds the merged text.
    private List<Child> SignificantChildren(in XPathNode parent)
    {
        var children = new List<Child>();
        var preserve = _options.StripWhitespace && PreservesSpace(parent);
        XPathNode text = default;
        string? value = null;
        StringBuilder? merged = null;

        for (var child = parent.FirstChild(); ; child = child.NextSibling())
        {
            var end = child.IsEmpty();
            if (
                !end
                && (
                    (child.Kind == XdmNodeKind.Comment && !_options.Comments)
                    || (child.Kind == XdmNodeKind.ProcessingInstruction && !_options.ProcessingInstructions)
                )
            )
            {
                continue;
            }

            if (!end && child.Kind == XdmNodeKind.Text)
            {
                if (value is null)
                {
                    text = child;
                    value = child.StringValue();
                }
                else
                {
                    _ = (merged ??= new StringBuilder(value)).Append(child.StringValue());
                }

                continue;
            }

            if (value is not null)
            {
                var whole = merged?.ToString() ?? value;
                if (!_options.StripWhitespace || preserve || !whole.AsSpan().Trim(" \t\r\n".AsSpan()).IsEmpty)
                {
                    children.Add(new Child(text, whole));
                }

                value = null;
                merged = null;
            }

            if (end)
            {
                return children;
            }

            children.Add(new Child(child, null));
        }
    }

    // The nearest xml:space attribute of the element or of an ancestor decides.
    private static bool PreservesSpace(XPathNode node)
    {
        for (; !node.IsEmpty(); node = node.Parent())
        {
            for (var attribute = node.FirstAttribute(); !attribute.IsEmpty(); attribute = attribute.NextAttribute())
            {
                var name = attribute.Name();
                var names = attribute.Tree!.Names;
                if (
                    string.Equals(names.GetString(name.Local), "space", StringComparison.Ordinal)
                    && string.Equals(
                        names.GetString(name.NamespaceUri),
                        QNames.InScopeNamespaces.XmlNamespace,
                        StringComparison.Ordinal
                    )
                )
                {
                    return string.Equals(attribute.StringValue(), "preserve", StringComparison.Ordinal);
                }
            }
        }

        return false;
    }

    // A node to compare; Text holds the merged value of a run of text nodes.
    private readonly struct Child
    {
        public Child(in XPathNode node, string? text)
        {
            Node = node;
            Text = text;
        }

        public XPathNode Node { get; }

        public string? Text { get; }
    }
}
