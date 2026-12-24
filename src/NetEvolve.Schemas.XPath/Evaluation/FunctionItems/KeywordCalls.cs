namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Keyword arguments of a static call (XPath 4.0): the call is rewritten to the positional call of the same function. Every built-in
/// function of the fn, math, map, and array namespaces is known by the parameter names of Functions and Operators 4.0
/// (<see cref="FunctionParameterNames"/>); every other function, host functions included, raises XPST0017. The names stay internal, and a
/// skipped parameter takes the literal default of the draft where it gives one.
/// </summary>
internal static class KeywordCalls
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string MapNamespace = FunctionNamespace + "/map";
    private const string ArrayNamespace = FunctionNamespace + "/array";
    private const string MathNamespace = FunctionNamespace + "/math";

    public static FunctionCall ToPositional(
        FunctionCall node,
        LoweringContext context,
        XPathHostRequirements activeHost
    )
    {
        var statics = context.StaticContext;
        var namespaceName = node.Name.NamespaceUri
            ?? (
                node.Name.Prefix is null
                    ? statics.UnprefixedFunctionNamespace(node.Name.LocalName, node.Arguments.Count)
                    : statics.DefaultFunctionNamespace
            );
        if (node.Name.Prefix is not null && !statics.TryResolveNamespace(node.Name.Prefix, out namespaceName))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, node.Name.Location.Offset, node.Name.Location.Length);
        }

        var key = KeyOf(namespaceName, node.Name.LocalName);
        if (!FunctionParameterNames.TryGet(key, out var parameters))
        {
            throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
        }

        var names = Array.ConvertAll(parameters, static parameter => parameter.Name);

        var positional = new List<Expression>();
        var slots = new Dictionary<int, Expression>();
        var arity = 0;
        foreach (var argument in node.Arguments)
        {
            if (argument is KeywordArgument keyword)
            {
                var index = keyword.Name.Prefix is null ? Array.IndexOf(names, keyword.Name.LocalName) : -1;
                if (index < positional.Count || slots.ContainsKey(index))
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
                : DefaultOf(node, parameters, i) is { } fallback ? fallback
                : throw XPathErrors.UnknownFunction(node.Name, arity, node.Location)
            );
        }

        // A host function of the same name shadows the built-in one and knows no parameter names.
        return
            FunctionItemLowerings.Resolve(node.Name, arity, node.Location, context, activeHost) is HostFunctionAdapter
            ? throw XPathErrors.UnknownFunction(node.Name, arity, node.Location)
            : new FunctionCall(node.Location, node.Name, positional);
    }

    // A function of the fn namespace is keyed by its local name, one of the map, array, and math namespaces by its prefix and local name.
    private static string KeyOf(string? namespaceName, string localName) =>
        namespaceName switch
        {
            FunctionNamespace => localName,
            MapNamespace => $"map:{localName}",
            ArrayNamespace => $"array:{localName}",
            MathNamespace => $"math:{localName}",
            _ => $"Q{{{namespaceName}}}{localName}",
        };

    private static Expression? DefaultOf(FunctionCall node, (string Name, string? Default)[] parameters, int index)
    {
        var text = index < parameters.Length ? parameters[index].Default : null;
        return text switch
        {
            null => null,
            "()" => new ParenthesizedExpression(node.Location, null),
            "{}" => new MapConstructor(node.Location, []),
            "." => new ContextItemExpression(node.Location),
            _ when text[0] is '"' or '\'' => new StringLiteral(node.Location, text.Substring(1, text.Length - 2)),
            _ => new IntegerLiteral(node.Location, text),
        };
    }
}
