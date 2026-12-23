namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Keyword arguments of a static call (XPath 4.0): the call is rewritten to the positional call of the same function. Only the built-in
/// functions in <see cref="Names"/> are known by parameter name (verified against the Functions and Operators 4.0 draft); every other
/// function, host functions included, raises XPST0017. ponytail: the names stay internal; the rest of the catalog comes in a later slice, and
/// a skipped parameter takes the default in <c>Defaults</c> where the table has one.
/// </summary>
internal static class KeywordCalls
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    private static readonly string[] SubstringNames = ["value", "substring", "collation"];

    private static readonly string[] SubsequenceNames = ["input", "subsequence", "compare"];

    private static readonly Dictionary<string, string[]> Names = new(StringComparer.Ordinal)
    {
        ["contains"] = SubstringNames,
        ["starts-with"] = SubstringNames,
        ["ends-with"] = SubstringNames,
        ["substring-before"] = SubstringNames,
        ["substring-after"] = SubstringNames,
        ["substring-before-last"] = SubstringNames,
        ["substring-after-last"] = SubstringNames,
        ["index-of-substring"] = ["value", "substring"],
        ["trim-space"] = ["value", "options"],
        ["pad-string"] = ["value", "length", "options"],
        ["char"] = ["value"],
        ["characters"] = ["value"],
        ["graphemes"] = ["value"],
        ["collation"] = ["options"],
        ["collation-available"] = ["collation"],
        ["hash"] = ["value", "algorithm", "options"],
        ["identity"] = ["input"],
        ["void"] = ["input"],
        ["insert-separator"] = ["input", "separator"],
        ["slice"] = ["input", "start", "end", "step"],
        ["atomic-equal"] = ["value1", "value2"],
        ["duplicate-values"] = ["values", "collation"],
        ["starts-with-subsequence"] = SubsequenceNames,
        ["ends-with-subsequence"] = SubsequenceNames,
        ["contains-subsequence"] = SubsequenceNames,
    };

    // The default of a parameter that a call skips, where the draft gives one that the function reads like the argument itself: fn:slice
    // takes 0 for every bound and step, and the subsequence functions take the empty sequence for the callback (fn:deep-equal#2).
    private static readonly Dictionary<string, string?[]> Defaults = new(StringComparer.Ordinal)
    {
        ["slice"] = [null, "0", "0", "0"],
        ["starts-with-subsequence"] = [null, null, "()"],
        ["ends-with-subsequence"] = [null, null, "()"],
        ["contains-subsequence"] = [null, null, "()"],
    };

    public static FunctionCall ToPositional(
        FunctionCall node,
        LoweringContext context,
        XPathHostRequirements activeHost
    )
    {
        var statics = context.StaticContext;
        var namespaceName = node.Name.NamespaceUri ?? statics.DefaultFunctionNamespace;
        if (node.Name.Prefix is not null && !statics.TryResolveNamespace(node.Name.Prefix, out namespaceName))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, node.Name.Location.Offset, node.Name.Location.Length);
        }

        if (namespaceName != FunctionNamespace || !Names.TryGetValue(node.Name.LocalName, out var names))
        {
            throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
        }

        var positional = new List<Expression>();
        var slots = new Dictionary<int, Expression>();
        var arity = 0;
        foreach (var argument in node.Arguments)
        {
            if (argument is KeywordArgument keyword)
            {
                var index = Array.IndexOf(names, keyword.Name.LocalName);
                if (index < positional.Count)
                {
                    // An unknown name, or a parameter that a positional argument already supplies.
                    throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
                }

                slots[index] = keyword.Value;
                arity = Math.Max(arity, index + 1);
            }
            else
            {
                positional.Add(argument);
                arity = positional.Count;
            }
        }

        for (var i = positional.Count; i < arity; i++)
        {
            // A skipped parameter takes its default value; a function that lists none for it is an unknown function.
            positional.Add(
                slots.TryGetValue(i, out var value) ? value
                : DefaultOf(node, i) is { } fallback ? fallback
                : throw XPathErrors.UnknownFunction(node.Name, arity, node.Location)
            );
        }

        // A host function of the same name shadows the built-in one and knows no parameter names.
        return
            FunctionItemLowerings.Resolve(node.Name, arity, node.Location, context, activeHost) is HostFunctionAdapter
            ? throw XPathErrors.UnknownFunction(node.Name, arity, node.Location)
            : new FunctionCall(node.Location, node.Name, positional);
    }

    private static Expression? DefaultOf(FunctionCall node, int index) =>
        Defaults.TryGetValue(node.Name.LocalName, out var defaults) && index < defaults.Length
            ? defaults[index] switch
            {
                "0" => new IntegerLiteral(node.Location, "0"),
                "()" => new ParenthesizedExpression(node.Location, null),
                _ => null,
            }
            : null;
}
