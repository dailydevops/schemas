namespace NetEvolve.Schemas.XPath.Functions.Regex;

using System;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:tokenize</c> (Functions and Operators 1.0, 7.6.4): the parts of the input between the matches of the pattern. A match at the
/// start of the input gives an empty first token, a match at the end an empty last token, and adjacent matches an empty token between
/// them; the empty input, and the empty sequence, give the empty sequence. A pattern that matches the zero-length string is FORX0003,
/// also for the empty input. This function has the two- and three-argument forms of XPath 2.0; the one-argument form is a function of its own in <c>Functions/Delta3</c>.
/// </summary>
/// <remarks>The tokens are read from the bounds of the matches, not from the non-matching segments, which leave the empty parts out. The number of tokens is bounded by the sequence size limit of the context.</remarks>
internal sealed class TokenizeFunction : BoundRegexFunction
{
    /// <summary>Initializes a new instance of the <see cref="TokenizeFunction"/> class.</summary>
    /// <param name="cache">The cache of the compiled patterns.</param>
    /// <param name="versions">The language versions of this registration; a registration without XPath 2.0 accepts the flag <c>q</c>.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="cache"/> is <see langword="null"/>.</exception>
    public TokenizeFunction(PatternCache cache, XPathVersionMask versions = XPathVersionMask.All)
        : base("tokenize", 2, 3, [OptionalString, PatternType(versions), FlagsType(versions)], cache, versions) { }

    private static XPathParameterType PatternType(XPathVersionMask versions) =>
        versions == XPathVersionMask.V40 ? OptionalString : OneString;

    /// <inheritdoc />
    internal override bool HasPattern(ReadOnlySpan<XdmSequence> arguments) => !arguments[1].IsEmpty;

    /// <inheritdoc />
    internal override XPathEvaluationStatus InvokeWithoutPattern(ref XPathFunctionCall invocation)
    {
        // XPath 4.0: the empty sequence as the pattern splits at whitespace, as tokenize(normalize-space($value), ' ') does, and the flags are ignored.
        var input = Text(invocation.Arguments[0]);
        var items = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, new SourceSpan(-1, 0));
        try
        {
            var position = 0;
            while (WhitespaceTokens.Next(input.AsSpan(), ref position, out var start, out var length))
            {
                items.Add(XdmItem.FromString(input.Substring(start, length)));
            }

            invocation.Result = items.ToSequence();
        }
        finally
        {
            items.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    /// <inheritdoc />
    internal override XPathEvaluationStatus InvokeBound(ref XPathFunctionCall invocation, RegexOperations operations)
    {
        if (!IsXPath40 && operations.MatchesEmptyString)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FORX0003);
        }

        var input = Text(invocation.Arguments[0]);
        if (input.Length == 0)
        {
            return XPathEvaluationStatus.Ok;
        }

        var items = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, new SourceSpan(-1, 0));
        var segments = new MatchSegmentEnumerator(operations, input.AsSpan());
        try
        {
            var start = 0;
            while (segments.MoveNext())
            {
                var segment = segments.Current;
                if (segment.Kind == MatchSegmentKind.Match)
                {
                    // XPath 4.0: a zero-length match at the start or the end of the input separates nothing; the first and the last token are there anyway.
                    if (segment.Length == 0 && (segment.Index == 0 || segment.Index == input.Length))
                    {
                        continue;
                    }

                    items.Add(XdmItem.FromString(input.Substring(start, segment.Index - start)));
                    start = segment.Index + segment.Length;
                }
            }

            if (segments.IsAborted)
            {
                throw RegexErrors.StepCeiling();
            }

            items.Add(XdmItem.FromString(input.Substring(start)));
            invocation.Result = items.ToSequence();
        }
        finally
        {
            segments.Dispose();
            items.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
