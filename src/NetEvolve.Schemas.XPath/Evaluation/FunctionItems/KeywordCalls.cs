namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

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

    public static Expression ToPositional(FunctionCall node, LoweringContext context, XPathHostRequirements activeHost)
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

        if (
            statics.LabeledRecordTypes is { } records
            && records.TryGet(new XPathQName(namespaceName!, node.Name.LocalName), out var record)
        )
        {
            return ToRecord(node, record, namespaceName!, context, activeHost);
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

    // The keyword call of a constructor function is the map of the supplied fields coerced to the record type, which is what the
    // constructor does with its arguments: a field that is left out, at any position, takes its initial value from the coercion.
    // ponytail: the placeholder ? is not accepted here (XPST0017); it needs a function item with the parameters of the constructor.
    private static CoerceExpression ToRecord(
        FunctionCall node,
        LabeledRecordType record,
        string namespaceName,
        LoweringContext context,
        XPathHostRequirements activeHost
    )
    {
        var parameters = new List<LabeledRecordField>();
        foreach (var field in record.Fields)
        {
            if (!field.IsFixed)
            {
                parameters.Add(field);
            }
        }

        // The constructor of the full arity tells the record type apart from a function of the same name, which wins by precedence.
        var constructor = FunctionItemLowerings.Resolve(
            node.Name,
            parameters.Count,
            node.Location,
            context,
            activeHost
        );
        if (!constructor.IsRecordConstructor || FunctionItemLowerings.HasPlaceholder(node.Arguments))
        {
            throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
        }

        var values = new Expression?[parameters.Count];
        for (var i = 0; i < node.Arguments.Count; i++)
        {
            var argument = node.Arguments[i];
            var index = i;
            if (argument is KeywordArgument keyword)
            {
                index = keyword.Name.Prefix is null
                    ? parameters.FindIndex(field =>
                        string.Equals(field.Name, keyword.Name.LocalName, StringComparison.Ordinal)
                    )
                    : -1;
                argument = keyword.Value;
            }

            if (index < 0 || index >= values.Length || values[index] is not null)
            {
                throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
            }

            values[index] = argument;
        }

        var entries = new List<MapEntry>(node.Arguments.Count);
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] is { } value)
            {
                var key = new StringLiteral(node.Location, parameters[i].Name);
                entries.Add(new MapEntry(node.Location, key, value));
            }
            else if (parameters[i].Initializer is null)
            {
                throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
            }
        }

        var type = new AtomicType(
            node.Location,
            new QualifiedName(node.Location, null, node.Name.LocalName, namespaceName)
        );
        return new CoerceExpression(
            node.Location,
            new MapConstructor(node.Location, entries),
            new SequenceType(node.Location, type, Occurrence.ExactlyOne)
        );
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
