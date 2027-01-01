namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// Keyword arguments of a static call (XPath 4.0): the call is rewritten to the positional call of the same function. Every built-in
/// function of the fn, math, map, and array namespaces is known by the parameter names of Functions and Operators 4.0
/// (<see cref="FunctionParameterNames"/>); a function that states its own parameter names (<see cref="XPathFunction.KeywordParameters"/>, a
/// stylesheet function) is bound by <see cref="TryBindNamed"/>; every other function raises XPST0017. The names stay internal, and a
/// skipped parameter takes the literal default of the draft where it gives one.
/// </summary>
internal static class KeywordCalls
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string MapNamespace = FunctionNamespace + "/map";
    private const string ArrayNamespace = FunctionNamespace + "/array";
    private const string MathNamespace = FunctionNamespace + "/math";
    private const string StringOfContextItem = "fn:string(.)";

    public static Expression ToPositional(
        FunctionCall node,
        LoweringContext context,
        XPathHostRequirements activeHost
    ) => ToPositional(node, context, activeHost, out _);

    /// <summary>Rewrites the keyword call of a function that has a table of parameter names to a positional call.</summary>
    /// <param name="node">The call.</param>
    /// <param name="context">The lowering context.</param>
    /// <param name="activeHost">The host slots and flags that the host provides.</param>
    /// <param name="inParameterOrder"><see langword="true"/> when the keyword arguments name their parameters in the order of the signature, so that the call does not reorder them.</param>
    /// <returns>The positional call, or the expression that stands for it.</returns>
    public static Expression ToPositional(
        FunctionCall node,
        LoweringContext context,
        XPathHostRequirements activeHost,
        out bool inParameterOrder
    )
    {
        inParameterOrder = true;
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
        if (
            !FunctionParameterNames.TryGet(key, out var parameters)
            && !TryGetConstructorParameters(statics, namespaceName, node.Name.LocalName, activeHost, out parameters)
        )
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
                // The parameters of the built-in functions are in no namespace.
                var name = FunctionItemLowerings.KeywordName(keyword, statics);
                var index = name.NamespaceName.Length == 0 ? Array.IndexOf(names, name.LocalName) : -1;
                if (index < positional.Count || slots.ContainsKey(index))
                {
                    // An unknown name, or a parameter that a positional argument already supplies.
                    throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
                }

                // A keyword that names a parameter before one that an earlier keyword named reorders the parameters of a partial application.
                inParameterOrder &= index >= arity;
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

    /// <summary>
    /// Binds the keyword call of a function that knows its parameter names (a stylesheet function): the arguments become the positional
    /// ones of the supplied parameters, in parameter order, and the function that the call reaches takes the default value of each
    /// optional parameter that the call skips. A function of the same name and another arity that the names do not fit is passed over.
    /// </summary>
    /// <param name="node">The call.</param>
    /// <param name="context">The lowering context.</param>
    /// <param name="activeHost">The host slots and flags that the host provides.</param>
    /// <param name="call">The call with the arguments of the supplied parameters.</param>
    /// <param name="function">The function that the call reaches.</param>
    /// <param name="openOrder">
    /// For a call with placeholders, the positions in <paramref name="call"/> of the placeholders in the order they were written, which is the order of the
    /// parameters of the function item that results; <see langword="null"/> when the call has none or they are in the order of the parameters.
    /// </param>
    /// <returns><see langword="true"/> when a function that knows its parameter names fits the call; <see langword="false"/> for any other name.</returns>
    /// <exception cref="XPathException">A function of that name knows its parameter names, but none of them fits the call (XPST0017).</exception>
    public static bool TryBindNamed(
        FunctionCall node,
        LoweringContext context,
        XPathHostRequirements activeHost,
        out FunctionCall call,
        out XPathFunction function,
        out int[]? openOrder
    )
    {
        call = node;
        function = null!;
        openOrder = null;
        var statics = context.StaticContext;
        var named = false;

        // A function can be reached with every number of arguments from the count of the call up to the arity of its signature.
        for (var arity = node.Arguments.Count; arity <= node.Arguments.Count + MaxSkippedLookahead; arity++)
        {
            // The namespace of an unprefixed name depends on the arity: a function in no namespace precedes the fn function of the same arity.
            var namespaceName = node.Name.NamespaceUri
                ?? (
                    node.Name.Prefix is null
                        ? statics.UnprefixedFunctionNamespace(node.Name.LocalName, arity)
                        : statics.DefaultFunctionNamespace
                );
            if (node.Name.Prefix is not null && !statics.TryResolveNamespace(node.Name.Prefix, out namespaceName))
            {
                return false;
            }

            var qualified = new XPathQName(namespaceName!, node.Name.LocalName);
            if (
                !FunctionCatalog.Default.Registry.TryResolve(statics, qualified, arity, activeHost, out var candidate)
                || candidate!.KeywordParameters is not { } parameters
            )
            {
                continue;
            }

            named = true;
            // The function that the runtime finds for the arity reached must be this one, not another of the same name.
            if (
                TryBind(
                    node,
                    statics,
                    parameters,
                    candidate.KeywordPlaceholders,
                    out var positional,
                    out var arityReached,
                    out var skipped,
                    out var written
                )
                && arityReached == arity
            )
            {
                call = positional;
                openOrder = written;
                function = candidate.BindKeywordCall(arityReached, skipped);
                return true;
            }
        }

        return named ? throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location) : false;
    }

    // The most parameters that a call can skip and still reach the function; a stylesheet function has far fewer parameters.
    private const int MaxSkippedLookahead = 63;

    private static bool TryBind(
        FunctionCall node,
        XPathStaticContext statics,
        IReadOnlyList<KeywordParameter> parameters,
        bool placeholders,
        out FunctionCall call,
        out int arity,
        out ulong skipped,
        out int[]? openOrder
    )
    {
        call = node;
        arity = 0;
        skipped = 0;
        openOrder = null;
        if (parameters.Count > MaxSkippedLookahead + 1)
        {
            return false;
        }

        var values = new Expression?[parameters.Count];
        var position = 0;
        var open = new List<int>();
        foreach (var argument in node.Arguments)
        {
            var index = position;
            var value = argument;
            if (argument is KeywordArgument keyword)
            {
                index = -1;
                var name = FunctionItemLowerings.KeywordName(keyword, statics);
                for (var i = 0; i < parameters.Count; i++)
                {
                    if (parameters[i].Name.Equals(name))
                    {
                        index = i;
                        break;
                    }
                }

                value = keyword.Value;
            }
            else
            {
                position++;
            }

            // An unknown name, a name given twice, a parameter that a positional argument supplies, and too many arguments.
            if (index < 0 || index >= values.Length || values[index] is not null)
            {
                return false;
            }

            if (value is ArgumentPlaceholder)
            {
                // A function that takes no placeholders next to its keywords is called the way it always was.
                if (!placeholders)
                {
                    return false;
                }

                open.Add(index);
            }

            values[index] = value;
            arity = Math.Max(arity, index + 1);
        }

        var arguments = new List<Expression>(node.Arguments.Count);
        for (var i = 0; i < arity; i++)
        {
            if (values[i] is { } supplied)
            {
                arguments.Add(supplied);
            }
            else if (parameters[i].Required)
            {
                return false;
            }
            else
            {
                skipped |= 1UL << i;
            }
        }

        // A required parameter after the last named one is missing as well.
        for (var i = arity; i < parameters.Count; i++)
        {
            if (parameters[i].Required)
            {
                return false;
            }
        }

        call = new FunctionCall(node.Location, node.Name, arguments);
        if (open.Count > 1)
        {
            // The function item takes its arguments in the order of the placeholders as written; the call holds them in the order of the parameters.
            var positions = new int[parameters.Count];
            var next = 0;
            for (var i = 0; i < arity; i++)
            {
                positions[i] = (skipped & (1UL << i)) == 0 ? next++ : -1;
            }

            var order = new int[open.Count];
            var inOrder = true;
            for (var i = 0; i < order.Length; i++)
            {
                order[i] = positions[open[i]];
                inOrder &= i == 0 || order[i] > order[i - 1];
            }

            openOrder = inOrder ? null : order;
        }

        return true;
    }

    // The keyword call of a constructor function is the map of the supplied fields coerced to the record type, which is what the
    // constructor does with its arguments: a field that is left out, at any position, takes its initial value from the coercion.
    // A placeholder ? leaves its field open: the call is the partial application of an inline function that builds the record (XPath 4.0, Partial Function Application).
    private static Expression ToRecord(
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
        if (!constructor.IsRecordConstructor)
        {
            throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
        }

        // A placeholder leaves a field open: the call is the inline function of the open fields, which builds the record (XPath 4.0, Partial Function Application).
        var hasPlaceholder = false;
        var positionalPlaceholder = false;
        var keywordSeen = false;
        var values = new Expression?[parameters.Count];
        for (var i = 0; i < node.Arguments.Count; i++)
        {
            var argument = node.Arguments[i];
            var index = i;
            if (argument is KeywordArgument keyword)
            {
                // The grammar gives a keyword an NCName, so it has no prefix.
                index = parameters.FindIndex(field =>
                    string.Equals(field.Name, keyword.Name.LocalName, StringComparison.Ordinal)
                );
                argument = keyword.Value;
            }

            keywordSeen |= node.Arguments[i] is KeywordArgument;

            // A positional placeholder cannot be mixed with keyword arguments; a keyword may take the placeholder as its value.
            if (argument is ArgumentPlaceholder && node.Arguments[i] is not KeywordArgument)
            {
                positionalPlaceholder = true;
            }

            hasPlaceholder |= argument is ArgumentPlaceholder;

            if (index < 0 || index >= values.Length || values[index] is not null)
            {
                throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
            }

            values[index] = argument;
        }

        if (positionalPlaceholder && keywordSeen)
        {
            throw XPathErrors.UnknownFunction(node.Name, node.Arguments.Count, node.Location);
        }

        // With a placeholder every supplied argument becomes a parameter of an inline function that builds the record, and the call is a partial application of
        // that function: the fixed arguments are evaluated once, when the function item is created. The parameter names hold a space, so no variable of the query has one.
        var entries = new List<MapEntry>(node.Arguments.Count);
        var functionParameters = new List<FunctionParameter>();
        var callArguments = new List<Expression>();
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] is { } value)
            {
                var key = new StringLiteral(node.Location, parameters[i].Name);
                if (hasPlaceholder)
                {
                    var name = new QualifiedName(node.Location, null, $"field {i}", null);
                    functionParameters.Add(new FunctionParameter(node.Location, name, null));
                    callArguments.Add(value);
                    value = new VariableReference(node.Location, name);
                }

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
        var built = new CoerceExpression(
            node.Location,
            new MapConstructor(node.Location, entries),
            new SequenceType(node.Location, type, Occurrence.ExactlyOne)
        );
        return hasPlaceholder
            ? new DynamicFunctionCall(
                node.Location,
                new InlineFunctionExpression(node.Location, functionParameters, null, built),
                callArguments
            )
            : built;
    }

    // A function of the fn namespace is keyed by its local name, one of the map, array, and math namespaces by its prefix and local name.
    // xs:T($value as xs:anyAtomicType? := .): every constructor function of the xs namespace, a type of the schema provider included, has this one parameter.
    private static readonly (string Name, string? Default)[] ConstructorParameters = [("value", ".")];

    private static bool TryGetConstructorParameters(
        XPathStaticContext statics,
        string? namespaceName,
        string localName,
        XPathHostRequirements activeHost,
        out (string Name, string? Default)[] parameters
    )
    {
        parameters = ConstructorParameters;
        return namespaceName is not null
            && namespaceName.Equals(XdmTypes.SchemaNamespace, StringComparison.Ordinal)
            && FunctionCatalog.Default.Registry.TryResolve(
                statics,
                new XPathQName(namespaceName, localName),
                1,
                activeHost,
                out var function
            )
            && function is ConstructorFunction or ListConstructorFunction or ErrorConstructorFunction;
    }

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
            // The default of a parameter that takes the string value of the context item; the name is fixed to the fn namespace, whatever the default function namespace is.
            StringOfContextItem => new FunctionCall(
                node.Location,
                new QualifiedName(node.Location, null, "string", FunctionNamespace),
                [new ContextItemExpression(node.Location)]
            ),
            _ when text[0] is '"' or '\'' => new StringLiteral(node.Location, text.Substring(1, text.Length - 2)),
            _ => new IntegerLiteral(node.Location, text),
        };
    }
}
