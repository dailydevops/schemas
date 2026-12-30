namespace NetEvolve.Schemas.XPath.Functions.Html;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The options of <c>fn:parse-html</c> and <c>fn:html-doc</c>, read under the option parameter conventions of Functions and Operators 4.0.</summary>
internal sealed class HtmlOptions
{
    private static readonly string[] Names = ["encoding", "fail-on-error"];

    /// <summary>Gets the encoding that the caller names, <see langword="null"/> for none.</summary>
    internal string? Encoding { get; private set; }

    /// <summary>Gets a value indicating whether a parse error raises a dynamic error.</summary>
    internal bool FailOnError { get; private set; }

    /// <summary>Reads the option map of a call.</summary>
    /// <param name="invocation">The call; the option map is the second argument when present.</param>
    /// <returns>The options.</returns>
    /// <exception cref="Errors.XPathException">An option is unknown or has the wrong type (XPTY0004).</exception>
    internal static HtmlOptions Read(ref XPathFunctionCall invocation)
    {
        var values = Xpath4TextFunction.ReadOptions(ref invocation, 1, Names);
        var context = invocation.Context;
        var options = new HtmlOptions();
        if (values[0] is { } encoding)
        {
            var converted = Convert(encoding, XPathItemType.String, Occurrence.ZeroOrOne, context);
            if (!converted.IsEmpty)
            {
                _ = converted[0].TryGetString(out var name);
                options.Encoding = name;
            }
        }

        if (values[1] is { } fail)
        {
            var converted = Convert(fail, XPathItemType.Boolean, Occurrence.ExactlyOne, context);
            options.FailOnError = converted[0].TryGetBoolean(out var flag) && flag;
        }

        return options;
    }

    private static XdmSequence Convert(
        in XdmSequence value,
        XPathItemType type,
        Occurrence occurrence,
        XPathEvaluationContext context
    ) => FunctionConversion.Convert(in value, new(type, occurrence), context.Annotations, context.Limits, context);
}
