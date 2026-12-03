namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Regexp;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Regex;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The string functions of the EXSLT Regular Expressions module (<c>http://exslt.org/regular-expressions</c>): <c>test</c> and
/// <c>replace</c>; the node-set function <c>match</c> is <see cref="ExsltRegexpMatchFunction"/>.
/// </summary>
/// <remarks>
/// Limitations: see <see cref="ExsltRegexpPattern"/>. <c>replace</c> without the flag <c>g</c> replaces the first match, with it
/// every match; the replacement is a plain string, <c>$</c> and <c>\</c> have no special meaning. A pattern that matches the empty
/// string matches before every character and at the end, so <c>replace('abc', 'x*', 'g', '-')</c> is <c>-a-b-c-</c>.
/// </remarks>
internal sealed class ExsltRegexpFunction : XPathFunction
{
    private static readonly XPathParameterType Argument = new(XPathItemType.String, Occurrence.ZeroOrOne);

    private readonly bool _replace;

    private ExsltRegexpFunction(string name, bool replace, params XPathParameterType[] parameters)
        : base(ExsltRegexp.Name(name), replace ? 4 : 2, parameters.Length, parameters) => _replace = replace;

    internal static ExsltRegexpFunction[] Create() =>
        [
            new("test", replace: false, Argument, Argument, Argument),
            new("replace", replace: true, Argument, Argument, Argument, Argument),
        ];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments.ToArray();
        var input = ExsltRegexpPattern.Text(arguments, 0);
        var operations = ExsltRegexpPattern.Compile(
            ExsltRegexpPattern.Text(arguments, 1),
            ExsltRegexpPattern.Text(arguments, 2),
            out var global
        );
        invocation.Result = XdmSequence.Create(
            _replace
                ? XdmItem.FromString(Replace(operations, input, ExsltRegexpPattern.Text(arguments, 3), global))
                : XdmItem.FromBoolean(IsMatch(operations, input))
        );
        return XPathEvaluationStatus.Ok;
    }

    private static bool IsMatch(RegexOperations operations, string input)
    {
        var matches = operations.EnumerateMatches(input.AsSpan());
        try
        {
            if (matches.MoveNext())
            {
                return true;
            }

            // A search that reached its ceiling before it found a match has no answer.
            return matches.IsAborted ? throw RegexErrors.StepCeiling() : false;
        }
        finally
        {
            matches.Dispose();
        }
    }

    private static string Replace(RegexOperations operations, string input, string replacement, bool global)
    {
        var builder = new StringBuilder();
        var last = 0;
        var matches = operations.EnumerateMatches(input.AsSpan());
        try
        {
            while (matches.MoveNext())
            {
                var match = matches.Current;
                _ = builder.Append(input, last, match.Index - last).Append(replacement);
                last = match.Index + match.Length;
                if (!global)
                {
                    break;
                }
            }

            if (matches.IsAborted)
            {
                throw RegexErrors.StepCeiling();
            }
        }
        finally
        {
            matches.Dispose();
        }

        return builder.Append(input, last, input.Length - last).ToString();
    }
}
