namespace NetEvolve.Schemas.XPath.Functions.Regex;

using System;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:matching-segments($value as xs:string?, $pattern as xs:string, $flags as xs:string? := "") as fn:matching-segment-record*</c>
/// (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): the matches of the pattern in the input, in input order. Each is a record
/// with the fields <c>substring</c>, <c>position</c>, and <c>groups</c>. The empty sequence is the empty input, which has one match for a pattern
/// that matches the zero-length string and none otherwise; a pattern that matches the zero-length string is allowed, as for <c>fn:matches</c>.
/// It exists in XPath 4.0 only. The records are labeled <c>fn:matching-segment-record</c> and <c>fn:captured-group-record</c>.
/// </summary>
/// <remarks>
/// <para>
/// The positions are 1-based and count code points, not UTF-16 code units. The map <c>groups</c> has one entry for each capture group that took part in
/// the match, keyed by the group number, with the record <c>captured-group-record</c> (<see langword="value"/>, <c>position</c>, <c>nr</c>, and <c>name</c>); a group
/// with an empty capture is present, and a group that took no part is absent.
/// </para>
/// <para>
/// Limitations: named capture groups are not part of the
/// regular expression dialect of the Xml package, so a pattern with <c>(?&lt;name&gt;</c> is FORX0002 and <c>name</c> is always the empty
/// sequence; the flag <c>c</c> (comments) is not a flag of the dialect (FORX0001). A group inside a loop reports its last iteration. The pattern follows
/// the syntax of XPath 4.0, so word boundaries and lookaround assertions are allowed, and a group inside a lookahead takes part like any other.
/// </para>
/// </remarks>
internal sealed class MatchingSegmentsFunction : BoundRegexFunction
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    /// <summary>Initializes a new instance of the <see cref="MatchingSegmentsFunction"/> class.</summary>
    /// <param name="cache">The cache of the compiled patterns.</param>
    /// <exception cref="ArgumentNullException"><paramref name="cache"/> is <see langword="null"/>.</exception>
    public MatchingSegmentsFunction(PatternCache cache)
        : base("matching-segments", 2, 3, [OptionalString, OneString, OptionalString], cache, XPathVersionMask.V40) { }

    /// <inheritdoc />
    internal override XPathEvaluationStatus InvokeBound(ref XPathFunctionCall invocation, RegexOperations operations)
    {
        // The empty sequence is the empty string, which a pattern that matches the zero-length string matches once.
        var input = Text(invocation.Arguments[0]);
        var items = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, new SourceSpan(-1, 0));
        var segments = new MatchSegmentEnumerator(operations, input.AsSpan());
        try
        {
            // Offset and code point count of the end of the previous segment: the positions are counted from here, so the input is read once.
            var offset = 0;
            var codePoints = 0;
            while (segments.MoveNext())
            {
                var segment = segments.Current;
                codePoints += CountCodePoints(input.AsSpan(offset, segment.Index - offset));
                offset = segment.Index;
                if (segment.Kind == MatchSegmentKind.Match)
                {
                    items.Add(XdmItem.FromFunction(ToRecord(input, segment, codePoints, operations)));
                }
            }

            if (segments.IsAborted)
            {
                throw RegexErrors.StepCeiling();
            }

            invocation.Result = items.ToSequence();
        }
        finally
        {
            segments.Dispose();
            items.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    private static XdmMap ToRecord(string input, in MatchSegment segment, int position, RegexOperations operations)
    {
        var groups = XdmMap.Empty;
        for (var number = 1; number <= segment.GroupCount; number++)
        {
            if (!segment.TryGetGroup(number, out var range))
            {
                continue;
            }

            var before = position + CountCodePoints(input.AsSpan(segment.Index, range.Offset - segment.Index));

            // A named capturing subexpression (#3503) is keyed by its name, and any other group by its number.
            var name = operations.GetGroupName(number);
            var group = XdmMap
                .Empty.Put(Key("value"), Text(input.Substring(range.Offset, range.Length)))
                .Put(Key("position"), Number(before + 1))
                .Put(Key("nr"), Number(number))
                .Put(Key("name"), name is null ? XdmSequence.Empty : Text(name));
            groups = groups.Put(
                name is null ? XdmItem.FromInteger(number) : XdmItem.FromString(name),
                Labeled(group, GroupRecord).ToSequence()
            );
        }

        return Labeled(
            XdmMap
                .Empty.Put(Key("substring"), Text(input.Substring(segment.Index, segment.Length)))
                .Put(Key("position"), Number(position + 1))
                .Put(Key("groups"), groups.ToSequence()),
            SegmentRecord
        );
    }

    private static readonly XPathQName SegmentRecord = new(FunctionNamespace, "matching-segment-record");

    private static readonly XPathQName GroupRecord = new(FunctionNamespace, "captured-group-record");

    // The records are labeled, so that they are instances of the built-in record types; a function that changes one (map:remove) gives an unlabeled map.
    private static XdmMap Labeled(XdmMap map, XPathQName name) =>
        BuiltInRecordTypes.TryGet(name, out var record) ? map.WithLabel(record) : map;

    private static int CountCodePoints(ReadOnlySpan<char> text)
    {
        var count = text.Length;
        for (var i = 1; i < text.Length; i++)
        {
            if (char.IsLowSurrogate(text[i]) && char.IsHighSurrogate(text[i - 1]))
            {
                count--;
            }
        }

        return count;
    }

    private static XdmItem Key(string name) => XdmItem.FromString(name);

    private static XdmSequence Text(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Number(int value) => XdmSequence.Create(XdmItem.FromInteger(value));
}
