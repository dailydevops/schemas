namespace NetEvolve.Schemas.XPath.Functions.AnalyzeString;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Regex;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:analyze-string</c> (Functions and Operators 3.1, 5.6.5): the segments of the input that the pattern divides, as the element
/// <c>analyze-string-result</c> with the children <c>match</c> and <c>non-match</c>; a <c>match</c> holds its text and the nested
/// elements named group with the attribute <c>nr</c>. The string value of the result is the input. The empty input, and the empty
/// sequence, give an element without children; a pattern that matches the zero-length string is FORX0003, also for the empty input.
/// The registration of XPath 4.0 reads the pattern with the regular expression syntax of Functions and Operators 4.0 (word boundaries and
/// lookaround assertions) and accepts the empty sequence for <c>$flags</c> (#3417). It returns a match of length zero as an empty
/// <c>match</c> element, also for the empty input, a group of an earlier iteration of a loop next to the group of the last iteration in input
/// order, and a group inside a lookahead as the element <c>lookahead-group</c> with the attributes <c>nr</c>, <see langword="value"/>, and <c>position</c>
/// (the 1-based position of the value in code points) and no content (#3460).
/// </summary>
/// <remarks>
/// Limitations: the result is annotated only through the untyped source of the context (a host typed document takes precedence, #52); the namespace nodes of the result are the default namespace only; the
/// node count of the result is bounded by the input length, not by a limit of the context. The tree is built by the
/// <see cref="XmlTreeBuilder"/> from the segments of the <see cref="MatchSegmentEnumerator"/>.
/// </remarks>
internal sealed class AnalyzeStringFunction : RegexFunction
{
    private const string Namespace = "http://www.w3.org/2005/xpath-functions";

    private readonly PatternCache _patterns;
    private readonly bool _xpath40;

    /// <summary>Initializes a new instance of the <see cref="AnalyzeStringFunction"/> class.</summary>
    /// <param name="cache">The cache of the compiled patterns.</param>
    /// <param name="versions">The language versions of this registration: XPath 3.0 and 3.1, or XPath 4.0, whose patterns follow the regular expression syntax of Functions and Operators 4.0 and whose <c>$flags</c> may be the empty sequence.</param>
    /// <exception cref="ArgumentNullException"><paramref name="cache"/> is <see langword="null"/>.</exception>
    public AnalyzeStringFunction(
        PatternCache cache,
        XPathVersionMask versions = XPathVersionMask.V30 | XPathVersionMask.V31
    )
        : base("analyze-string", 2, 3, [OptionalString, OneString, FlagsType(versions)], cache, versions)
    {
        _patterns = cache;
        _xpath40 = versions == XPathVersionMask.V40;
    }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var operations = Compile(invocation.Arguments, 2);
        if (!_xpath40 && operations.MatchesEmptyString)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FORX0003);
        }

        var groups = new GroupShape(
            _patterns.GroupParents(operations),
            _patterns.GroupsInLookahead(operations),
            operations
        );
        var input = Text(invocation.Arguments[0]);
        var positions = new CodePointCursor(input);
        using var builder = new XmlTreeBuilder(trackPositions: false);
        var names = new Names(builder.Names);
        var root = names.Name("analyze-string-result");
        builder.StartElement(root, default);
        builder.NamespaceDeclaration(default, root.NamespaceUri);
        builder.EndAttributes();

        var segments = new MatchSegmentEnumerator(operations, input.AsSpan());
        try
        {
            while (segments.MoveNext())
            {
                var segment = segments.Current;
                if (segment.Kind == MatchSegmentKind.Match)
                {
                    // Before XPath 4.0 an assertion can match the zero-length string only in a context that the empty input does not show.
                    if (!_xpath40 && segment.Text.Length == 0)
                    {
                        throw XPathErrors.Exception(XPathErrorCodes.FORX0003);
                    }

                    if (_xpath40)
                    {
                        WriteMatch(builder, names, segment, groups, ref positions);
                    }
                    else
                    {
                        WriteMatchLegacy(builder, names, segment, groups.Parents);
                    }
                }
                else
                {
                    var name = names.Name("non-match");
                    builder.StartElement(name, default);
                    builder.Text(segment.Text, XmlTextKind.Text);
                    builder.EndElement(name);
                }
            }

            if (segments.IsAborted)
            {
                throw RegexErrors.StepCeiling();
            }
        }
        finally
        {
            segments.Dispose();
        }

        builder.EndElement(root);
        var document = builder.Complete().Document;
        AnalyzeStringAnnotationSource.Register(document.Tree!);

        // Leaves the fast paths of the untyped source for this context; a host typed document keeps its precedence.
        if (ReferenceEquals(invocation.Context.UnvalidatedAnnotations, UntypedAnnotationSource.Instance))
        {
            invocation.Context.Annotations = AnalyzeStringAnnotationSource.Instance;
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(document)));
        return XPathEvaluationStatus.Ok;
    }

    // The groups of a match, in input order: a group that took part is an element of the match. The order of the numbers is the order of the
    // opening parentheses, which differs from the input order when a loop keeps a group of an earlier iteration, so the groups are sorted by
    // their start. The pattern decides the nesting where the bounds allow both (an empty group at the end of an enclosing group), and a group
    // opens inside an open element only when that element encloses it in the pattern.
    private static void WriteMatch(
        XmlTreeBuilder builder,
        Names names,
        in MatchSegment segment,
        GroupShape groups,
        ref CodePointCursor positions
    )
    {
        var match = names.Name("match");
        builder.StartElement(match, default);

        var text = segment.Text;
        var candidates = Candidates(segment, groups);
        var open = new Stack<(XmlName Name, int End, int Number)>();
        var position = 0;
        foreach (var candidate in candidates)
        {
            // Closes the elements that do not enclose the group: the pattern says so, or the bounds do.
            while (
                open.Count > 0
                && !(
                    groups.IsAncestor(open.Peek().Number, candidate.Number)
                    && candidate.Start >= position
                    && candidate.End <= open.Peek().End
                )
            )
            {
                position = Close(builder, open, text, position);
            }

            // A group that starts inside text that an earlier element closed cannot be placed.
            if (candidate.Start < position)
            {
                continue;
            }

            builder.Text(text.Slice(position, candidate.Start - position), XmlTextKind.Text);
            position = candidate.Start;
            var group = names.Name(candidate.IsLookahead ? "lookahead-group" : "group");
            builder.StartElement(group, default);
            builder.Attribute(
                names.Name("nr", false),
                candidate.Number.ToString(CultureInfo.InvariantCulture).AsSpan()
            );

            // A named capturing subexpression (#3503) also carries its name.
            if (groups.NameOf(candidate.Number) is { } groupName)
            {
                builder.Attribute(names.Name("name", false), groupName.AsSpan());
            }

            if (candidate.IsLookahead)
            {
                builder.Attribute(names.Name("value", false), segment.GetGroupText(candidate.Number));
                builder.Attribute(
                    names.Name("position", false),
                    positions.PositionOf(candidate.ValueOffset).ToString(CultureInfo.InvariantCulture).AsSpan()
                );
                builder.EndAttributes();
                builder.EndElement(group);
            }
            else
            {
                builder.EndAttributes();
                open.Push((group, candidate.End, candidate.Number));
            }
        }

        while (open.Count > 0)
        {
            position = Close(builder, open, text, position);
        }

        builder.Text(text.Slice(position), XmlTextKind.Text);
        builder.EndElement(match);
    }

    // The groups that took part in the match and that the match element can hold, sorted by start and then by number. A group inside a
    // lookahead can capture text outside the match: its element is empty and sits where the assertion was evaluated, which is the start of
    // the capture limited to the bounds of the match. A group that overlaps the capture of its enclosing group without lying inside it is
    // a leftover that cannot be nested, and is left out.
    private static List<Candidate> Candidates(in MatchSegment segment, GroupShape groups)
    {
        var length = segment.Length;
        var list = new List<Candidate>();
        for (var number = 1; number <= segment.GroupCount; number++)
        {
            if (!segment.TryGetGroup(number, out var range))
            {
                continue;
            }

            var start = range.Offset - segment.Index;
            var end = start + range.Length;
            if (groups.IsInLookahead(number))
            {
                var anchor = Math.Min(Math.Max(start, 0), length);
                list.Add(new Candidate(number, anchor, anchor, range.Offset, true));
            }
            else if (start >= 0 && end <= length)
            {
                list.Add(new Candidate(number, start, end, range.Offset, false));
            }
        }

        // A group whose capture overlaps that of its enclosing group without lying inside it or beside it is dropped.
        var kept = new List<Candidate>(list.Count);
        foreach (var candidate in list)
        {
            var parent = groups.ParentOf(candidate.Number);
            var overlaps = false;
            if (!candidate.IsLookahead && parent != 0)
            {
                foreach (var other in list)
                {
                    if (other.Number == parent && !other.IsLookahead)
                    {
                        overlaps =
                            candidate.Start < other.End
                            && candidate.End > other.Start
                            && (candidate.Start < other.Start || candidate.End > other.End);
                        break;
                    }
                }
            }

            if (!overlaps)
            {
                kept.Add(candidate);
            }
        }

        kept.Sort(static (a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.Number.CompareTo(b.Number));
        return kept;
    }

    private static int Close(
        XmlTreeBuilder builder,
        Stack<(XmlName Name, int End, int Number)> open,
        ReadOnlySpan<char> text,
        int position
    )
    {
        var (name, end, _) = open.Pop();
        builder.Text(text.Slice(position, end - position), XmlTextKind.Text);
        builder.EndElement(name);
        return end;
    }

    private readonly struct Candidate(int number, int start, int end, int valueOffset, bool isLookahead)
    {
        public int Number { get; } = number;

        public int Start { get; } = start;

        public int End { get; } = end;

        public int ValueOffset { get; } = valueOffset;

        public bool IsLookahead { get; } = isLookahead;
    }

    /// <summary>The shape of the capture groups of a pattern: the enclosing group of each, and whether it lies inside a lookahead.</summary>
    private sealed class GroupShape(int[] parents, bool[] lookaheads, RegexOperations operations)
    {
        public int[] Parents => parents;

        public string? NameOf(int number) => operations.GetGroupName(number);

        public int ParentOf(int number) => parents[number];

        public bool IsInLookahead(int number) => lookaheads[number];

        /// <summary>Asks whether a group encloses another in the pattern, at any depth.</summary>
        public bool IsAncestor(int ancestor, int number)
        {
            for (var parent = parents[number]; parent != 0; parent = parents[parent])
            {
                if (parent == ancestor)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Counts the code points before an offset of the input, moving from the offset of the previous question so that a run of questions in input order reads the input once.</summary>
    private struct CodePointCursor(string input)
    {
        private int _offset;
        private int _count;

        /// <summary>Gets the 1-based position, in code points, of the code unit at an offset.</summary>
        public int PositionOf(int offset)
        {
            if (offset >= _offset)
            {
                _count += CountCodePoints(input.AsSpan(_offset, offset - _offset));
            }
            else
            {
                _count -= CountCodePoints(input.AsSpan(offset, _offset - offset));
            }

            _offset = offset;
            return _count + 1;
        }

        private static int CountCodePoints(ReadOnlySpan<char> span)
        {
            var count = span.Length;
            for (var i = 1; i < span.Length; i++)
            {
                if (char.IsLowSurrogate(span[i]) && char.IsHighSurrogate(span[i - 1]))
                {
                    count--;
                }
            }

            return count;
        }
    }

    // XPath 3.0 and 3.1: the groups in the order of their numbers; a capture that an earlier iteration of a loop left behind cannot be nested and is skipped.
    private static void WriteMatchLegacy(XmlTreeBuilder builder, Names names, in MatchSegment segment, int[] parents)
    {
        var match = names.Name("match");
        builder.StartElement(match, default);

        // Groups are numbered by their opening parenthesis, so reading them in order opens enclosing groups first.
        var open = new Stack<(XmlName Name, int End, int Number)>();
        var position = 0;
        var text = segment.Text;
        for (var number = 1; number <= segment.GroupCount; number++)
        {
            if (!segment.TryGetGroup(number, out var range))
            {
                continue;
            }

            var start = range.Offset - segment.Index;

            // The enclosing group of the pattern decides the nesting, not the bounds: an empty group at the end of
            // an enclosing group has the same bounds as a following sibling.
            var parent = parents[number];
            while (open.Count > 0 && open.Peek().Number != parent && (parent == 0 || Contains(open, parent)))
            {
                position = CloseLegacy(builder, open, text, position);
            }

            // The enclosing group took no part in the match, so a capture of this group is stale.
            if (parent != 0 && (open.Count == 0 || open.Peek().Number != parent))
            {
                continue;
            }

            // A quantified group can keep a capture from an earlier iteration that lies before the current position
            // or outside the enclosing open group. Such a capture cannot be nested in the tree, so it is skipped.
            // A group inside a lookahead or lookbehind assertion can capture text outside the match, which the match element cannot hold.
            if (
                start < position
                || start + range.Length > text.Length
                || (open.Count > 0 && start + range.Length > open.Peek().End)
            )
            {
                continue;
            }

            builder.Text(text.Slice(position, start - position), XmlTextKind.Text);
            position = start;
            var group = names.Name("group");
            builder.StartElement(group, default);
            builder.Attribute(names.Name("nr", false), number.ToString(CultureInfo.InvariantCulture).AsSpan());
            builder.EndAttributes();
            open.Push((group, start + range.Length, number));
        }

        while (open.Count > 0)
        {
            position = CloseLegacy(builder, open, text, position);
        }

        builder.Text(text.Slice(position), XmlTextKind.Text);
        builder.EndElement(match);
    }

    private static bool Contains(Stack<(XmlName Name, int End, int Number)> open, int number)
    {
        foreach (var (_, _, candidate) in open)
        {
            if (candidate == number)
            {
                return true;
            }
        }

        return false;
    }

    private static int CloseLegacy(
        XmlTreeBuilder builder,
        Stack<(XmlName Name, int End, int Number)> open,
        ReadOnlySpan<char> text,
        int position
    )
    {
        var (name, end, _) = open.Pop();
        builder.Text(text.Slice(position, end - position), XmlTextKind.Text);
        builder.EndElement(name);
        return end;
    }

    /// <summary>Interns the names of the result elements in the name table of the builder.</summary>
    private readonly struct Names(XmlNameTable table)
    {
        public XmlName Name(string local, bool inNamespace = true) =>
            new(default, table.Intern(local.AsSpan()), inNamespace ? table.Intern(Namespace.AsSpan()) : default);
    }
}
