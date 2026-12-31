namespace NetEvolve.Schemas.XPath.Functions.Regex;

using System;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:replace</c> (Functions and Operators 1.0, 7.6.3): every match of the pattern is replaced by the replacement string; an input
/// without a match, and the empty input, are returned as they are. A pattern that matches the zero-length string is FORX0003 (also for
/// the empty input), and a lone dollar sign or backslash in the replacement string is FORX0004, which is checked after FORX0003 and also
/// when nothing matches. With the flag <c>q</c> (XPath 3.0 and later) the replacement string is literal: <c>$</c> and <c>\</c> have no
/// special meaning and FORX0004 cannot occur.
/// </summary>
/// <remarks>
/// <para>The result is built in a stack buffer that grows into a pooled array under the string length limit of the context, so only the result string is allocated.</para>
/// <para>
/// XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): a pattern that matches the zero-length string is allowed, so every
/// zero-length match is replaced too; the empty sequence stands for the empty replacement string and for no flags; and the replacement can be a
/// function item, called once for each match with the matched text and a map from the group number to the text of the group (both
/// <c>xs:untypedAtomic</c>, a group that took no part has no entry). A function item of arity 0, 1, or 2 is accepted, and the string value of its
/// result is the replacement; the string syntax of the replacement is not read for a function result, so the flag <c>q</c> does not change it.
/// </para>
/// </remarks>
internal sealed class ReplaceFunction : BoundRegexFunction
{
    private const int InitialBuffer = 256;

    /// <summary>Initializes a new instance of the <see cref="ReplaceFunction"/> class.</summary>
    /// <param name="cache">The cache of the compiled patterns.</param>
    /// <param name="versions">The language versions of this registration; a registration without XPath 2.0 accepts the flag <c>q</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="cache"/> is <see langword="null"/>.</exception>
    public ReplaceFunction(PatternCache cache, XPathVersionMask versions = XPathVersionMask.All)
        : base(
            "replace",
            3,
            4,
            [OptionalString, OneString, ReplacementType(versions), FlagsType(versions)],
            cache,
            versions
        ) { }

    /// <inheritdoc />
    internal override XPathEvaluationStatus InvokeBound(ref XPathFunctionCall invocation, RegexOperations operations)
    {
        var input = Text(invocation.Arguments[0]);
        XdmFunction? callback = null;
        string replacement;
        if (!IsXPath40)
        {
            replacement = Text(invocation.Arguments[2]);
            if (operations.MatchesEmptyString)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FORX0003);
            }
        }
        else
        {
            callback = ReadReplacement(invocation.Arguments[2], invocation.Context, out replacement);
        }

        var literal = Cache.IsLiteral(operations);
        if (
            callback is null
            && !literal
            && !ReplacementSyntax.IsValid(replacement.AsSpan(), IsXPath40 ? operations : null)
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.FORX0004);
        }

        if (callback is { Arity: > 2 })
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        Return(ref invocation, Replace(operations, input, replacement, literal, callback, invocation.Context));
        return XPathEvaluationStatus.Ok;
    }

    private static XPathParameterType ReplacementType(XPathVersionMask versions) =>
        versions == XPathVersionMask.V40 ? new(XPathItemType.Item, Occurrence.ZeroOrOne) : OneString;

    // The replacement of XPath 4.0 is a function item, the empty sequence (the empty string), or a value that converts to xs:string as the
    // function conversion rules do for xs:string?: a node is atomized, an xs:untypedAtomic is cast, an xs:anyURI is promoted, anything else is XPTY0004.
    private static XdmFunction? ReadReplacement(
        in XdmSequence argument,
        XPathEvaluationContext context,
        out string text
    )
    {
        text = string.Empty;
        if (argument.IsEmpty)
        {
            return null;
        }

        if (argument.Count > 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (argument[0].TryGetFunction(out var function))
        {
            return function;
        }

        var converted = FunctionConversion.Convert(
            argument,
            OptionalString,
            context.Annotations,
            context.Limits,
            context
        );
        text = Text(converted);
        return null;
    }

    private static string Replace(
        RegexOperations operations,
        string input,
        string replacement,
        bool literal,
        XdmFunction? callback,
        XPathEvaluationContext context
    )
    {
        Span<char> initial = stackalloc char[InitialBuffer];
        var builder = new TextBuilder(initial, context.Limits);
        var segments = new MatchSegmentEnumerator(operations, input.AsSpan());
        try
        {
            var replaced = false;
            while (segments.MoveNext())
            {
                var segment = segments.Current;
                if (segment.Kind == MatchSegmentKind.Match)
                {
                    replaced = true;
                    if (callback is not null)
                    {
                        builder.Append(CallReplacement(callback, context, input, in segment, operations).AsSpan());
                    }
                    else if (literal)
                    {
                        builder.Append(replacement.AsSpan());
                    }
                    else
                    {
                        ReplacementExpander.Append(ref builder, replacement.AsSpan(), in segment, operations);
                    }
                }
                else
                {
                    builder.Append(segment.Text);
                }
            }

            if (segments.IsAborted)
            {
                throw RegexErrors.StepCeiling();
            }

            return replaced ? builder.ToString() : input;
        }
        finally
        {
            segments.Dispose();
            builder.Dispose();
        }
    }

    // Calls the replacement function for one match: the matched text, and for an arity of 2 the groups, as xs:untypedAtomic; the result is its string value.
    private static string CallReplacement(
        XdmFunction callback,
        XPathEvaluationContext context,
        string input,
        in MatchSegment segment,
        RegexOperations operations
    )
    {
        var arguments = new XdmSequence[callback.Arity];
        if (arguments.Length > 0)
        {
            arguments[0] = XdmSequence.Create(XdmItem.FromUntypedAtomic(segment.Text.ToString()));
        }

        if (arguments.Length > 1)
        {
            var groups = XdmMap.Empty;
            for (var number = 1; number <= segment.GroupCount; number++)
            {
                if (segment.TryGetGroup(number, out var range))
                {
                    var text = XdmItem.FromUntypedAtomic(input.Substring(range.Offset, range.Length));

                    // A named capturing subexpression (#3503) is keyed by its name, and any other group by its number.
                    var name = operations.GetGroupName(number);
                    groups = groups.Put(
                        name is null ? XdmItem.FromInteger(number) : XdmItem.FromString(name),
                        XdmSequence.Create(text)
                    );
                }
            }

            arguments[1] = groups.ToSequence();
        }

        var result = FunctionInvoker.Call(callback, context, arguments, default);
        if (result.Count > 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (result.IsEmpty)
        {
            return string.Empty;
        }

        var item = result[0];
        return item.TryGetNode(out var node) ? node.StringValue() : StringFunction.OfAtomic(in item);
    }
}
