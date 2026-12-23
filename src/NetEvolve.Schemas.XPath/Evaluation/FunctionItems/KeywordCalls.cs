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
    private const string MapNamespace = FunctionNamespace + "/map";
    private const string ArrayNamespace = FunctionNamespace + "/array";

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

        // The higher-order functions of Functions and Operators 4.0 (#2776).
        ["for-each"] = ["input", "action"],
        ["filter"] = ["input", "predicate"],
        ["fold-left"] = ["input", "init", "action"],
        ["fold-right"] = ["input", "init", "action"],
        ["for-each-pair"] = ["input1", "input2", "action"],
        ["sort"] = ["input", "collation", "key"],
        ["apply"] = ["function", "arguments"],
        ["while-do"] = ["input", "predicate", "action"],
        ["do-until"] = ["input", "action", "predicate"],
        ["every"] = ["input", "predicate"],
        ["some"] = ["input", "predicate"],
        ["index-where"] = ["input", "predicate"],
        ["take-while"] = ["input", "predicate"],
        ["drop-while"] = ["input", "predicate"],
        ["partition"] = ["input", "split-when"],
        ["scan"] = ["input", "init", "action"],
        ["highest"] = ["input", "collation", "key"],
        ["lowest"] = ["input", "collation", "key"],
        ["sort-by"] = ["input", "keys"],
        ["sort-with"] = ["input", "comparators"],
        ["partial-apply"] = ["function", "arguments"],
        ["op"] = ["operator"],
        ["transitive-closure"] = ["node", "step"],
        ["function-annotations"] = ["function"],
        [MapKey("get")] = ["map", "key", "default"],
        [MapKey("for-each")] = ["map", "action"],
        [ArrayKey("get")] = ["array", "position", "default"],
        [ArrayKey("for-each")] = ["array", "action"],
        [ArrayKey("filter")] = ["array", "predicate"],
        [ArrayKey("fold-left")] = ["array", "init", "action"],
        [ArrayKey("fold-right")] = ["array", "init", "action"],
        [ArrayKey("for-each-pair")] = ["array1", "array2", "action"],
        [ArrayKey("sort")] = ["array", "collation", "key"],

        // The functions of the map and array namespaces are keyed by the expanded name, because slice, build, and the like repeat.
        [MapKey("items")] = ["map"],
        [MapKey("entries")] = ["map"],
        [MapKey("empty")] = ["map"],
        [MapKey("filter")] = ["map", "predicate"],
        [MapKey("build")] = ["input", "key", "value", "options"],
        [ArrayKey("empty")] = ["array"],
        [ArrayKey("index-of")] = ["array", "target", "collation"],
        [ArrayKey("index-where")] = ["array", "predicate"],
        [ArrayKey("slice")] = ["array", "start", "end", "step"],
        [ArrayKey("foot")] = ["array"],
        [ArrayKey("trunk")] = ["array"],
        [ArrayKey("build")] = ["input", "action"],
        [ArrayKey("split")] = ["array"],
        [ArrayKey("sort-by")] = ["array", "keys"],
        [ArrayKey("sort-with")] = ["array", "comparators"],
        [ArrayKey("items")] = ["array"],
    };

    // The default of a parameter that a call skips, where the draft gives one that the function reads like the argument itself: fn:slice
    // takes 0 for every bound and step, and the subsequence functions take the empty sequence for the callback (fn:deep-equal#2).
    private static readonly Dictionary<string, string?[]> Defaults = new(StringComparer.Ordinal)
    {
        ["slice"] = [null, "0", "0", "0"],
        ["sort"] = [null, "()", "()"],
        ["every"] = [null, "()"],
        ["some"] = [null, "()"],
        ["highest"] = [null, "()", "()"],
        ["lowest"] = [null, "()", "()"],
        [ArrayKey("sort")] = [null, "()", "()"],
        ["starts-with-subsequence"] = [null, null, "()"],
        ["ends-with-subsequence"] = [null, null, "()"],
        ["contains-subsequence"] = [null, null, "()"],
        [MapKey("build")] = [null, "()", "()", "()"],
        [ArrayKey("index-of")] = [null, null, "()"],
        [ArrayKey("slice")] = [null, "0", "0", "0"],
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

        var key = KeyOf(namespaceName, node.Name.LocalName);
        if (!Names.TryGetValue(key, out var names))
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
                : DefaultOf(node, key, i) is { } fallback ? fallback
                : throw XPathErrors.UnknownFunction(node.Name, arity, node.Location)
            );
        }

        // A host function of the same name shadows the built-in one and knows no parameter names.
        return
            FunctionItemLowerings.Resolve(node.Name, arity, node.Location, context, activeHost) is HostFunctionAdapter
            ? throw XPathErrors.UnknownFunction(node.Name, arity, node.Location)
            : new FunctionCall(node.Location, node.Name, positional);
    }

    private static string MapKey(string localName) => KeyOf(MapNamespace, localName);

    private static string ArrayKey(string localName) => KeyOf(ArrayNamespace, localName);

    // A function of the fn namespace is keyed by its local name, a function of another namespace by its expanded name.
    private static string KeyOf(string? namespaceName, string localName) =>
        namespaceName == FunctionNamespace ? localName : $"Q{{{namespaceName}}}{localName}";

    private static Expression? DefaultOf(FunctionCall node, string key, int index) =>
        Defaults.TryGetValue(key, out var defaults) && index < defaults.Length
            ? defaults[index] switch
            {
                "0" => new IntegerLiteral(node.Location, "0"),
                "()" => new ParenthesizedExpression(node.Location, null),
                _ => null,
            }
            : null;
}
