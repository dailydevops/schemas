namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The registration file of the lowerings of this folder: inline function expressions, named function references, and dynamic function
/// calls (XPath 3.0, 3.1.6, 3.1.7, and 3.2.2); the static call with a placeholder is lowered by the engine through <see cref="LowerPartial"/>.
/// </summary>
/// <remarks>
/// An inline function captures the variables that its body references and that it does not declare, by value, when the function item
/// is created. Limitation: the static context of the body is the one of the expression, so a function item that is passed to another
/// compilation keeps its own bindings.
/// </remarks>
internal static class FunctionItemLowerings
{
    /// <summary>Registers the lowerings of this folder.</summary>
    /// <param name="registry">The registry.</param>
    /// <param name="activeHost">The host slots and flags that the host provides; a named reference resolves against the functions that they leave visible.</param>
    /// <exception cref="System.InvalidOperationException">A node kind already has a lowering.</exception>
    public static void Register(LoweringRegistry registry, XPathHostRequirements activeHost)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.Register<InlineFunctionExpression>(static (node, context) => LowerInline(node, context));
        registry.Register<NamedFunctionReference>(
            (node, context) =>
                new NamedReferenceNode(
                    Resolve(node.Name, node.Arity, node.Location, context, activeHost),
                    node.Arity,
                    context.StaticContext.Version
                )
        );
        registry.Register<DynamicFunctionCall>(static (node, context) => LowerDynamic(node, context));
    }

    /// <summary>Resolves the name and arity of a call or a reference against the host functions of the static context and the built-in catalog.</summary>
    /// <param name="name">The function name; an unprefixed name is in the default function namespace.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="location">The location reported for XPST0017, usually the whole call.</param>
    /// <param name="context">The lowering context.</param>
    /// <param name="activeHost">The host slots and flags that the host provides.</param>
    /// <returns>The function; <c>fn:function-lookup</c> is bound to the static context of the compilation.</returns>
    /// <exception cref="XPathException">The prefix is undeclared (XPST0081) or no function matches (XPST0017).</exception>
    public static XPathFunction Resolve(
        QualifiedName name,
        int arity,
        SourceSpan location,
        LoweringContext context,
        XPathHostRequirements activeHost
    )
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(context);

        var statics = context.StaticContext;
        // A Q{uri}local name carries its namespace and has no prefix (XPath 3.1, 3.1.5 and 3.1.6).
        if (string.Equals(name.NamespaceUri, "http://www.w3.org/2000/xmlns/", StringComparison.Ordinal))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XQST0070, name.Location.Offset, name.Location.Length);
        }

        var namespaceName = name.NamespaceUri
            ?? (
                name.Prefix is null
                    ? statics.UnprefixedFunctionNamespace(name.LocalName, arity)
                    : statics.DefaultFunctionNamespace
            );
        if (name.Prefix is not null && !statics.TryResolveNamespace(name.Prefix, out namespaceName))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
        }

        return FunctionCatalog.Default.Registry.TryResolve(
            statics,
            new XPathQName(namespaceName!, name.LocalName),
            arity,
            activeHost,
            out var function
        )
            ? FunctionLookupFunction.Bind(function!, statics, activeHost)
            : throw XPathErrors.UnknownFunction(name, arity, location);
    }

    /// <summary>Determines whether a list of arguments holds a placeholder, which makes the call a partial function application.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns><see langword="true"/> when an argument is <c>?</c>.</returns>
    public static bool HasPlaceholder(IReadOnlyList<Expression> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i] is ArgumentPlaceholder)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lowers a static call with a placeholder: the partial application of the named function.</summary>
    /// <param name="node">The call.</param>
    /// <param name="function">The function the call resolved to.</param>
    /// <param name="context">The lowering context.</param>
    /// <returns>The executable node.</returns>
    /// <param name="keywordsInOrder"><see langword="false"/> when the keyword arguments of the call named the parameters out of the order of the signature.</param>
    /// <param name="openOrder">The positions of the placeholders in the order of the parameters of the resulting function item, <see langword="null"/> for the order of the call.</param>
    public static ExecutableNode LowerPartial(
        FunctionCall node,
        XPathFunction function,
        LoweringContext context,
        bool keywordsInOrder = true,
        int[]? openOrder = null
    )
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(context);

        return new PartialApplicationNode(
            new NamedReferenceNode(function, node.Arguments.Count, context.StaticContext.Version),
            LowerPartialArguments(node.Arguments, context),
            node.Location,
            keywordsInOrder && openOrder is null && RetainsName(node.Arguments, context),
            openOrder: openOrder
        );
    }

    /// <summary>Determines whether a list of arguments holds a keyword argument (XPath 4.0).</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns><see langword="true"/> when an argument is <c>name := value</c>.</returns>
    public static bool HasKeyword(IReadOnlyList<Expression> arguments)
    {
        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i] is KeywordArgument)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Expands the name of a keyword argument (XPath 4.0); a name without a prefix is in no namespace.
    /// </summary>
    /// <param name="keyword">The argument.</param>
    /// <param name="statics">The static context that binds the prefixes.</param>
    /// <returns>The expanded name.</returns>
    /// <exception cref="XPathException">The prefix is not bound (XPST0081).</exception>
    public static XPathQName KeywordName(KeywordArgument keyword, XPathStaticContext statics)
    {
        var name = keyword.Name;
        if (name.Prefix is null)
        {
            return new XPathQName(name.NamespaceUri ?? string.Empty, name.LocalName);
        }

        return statics.TryResolveNamespace(name.Prefix, out var namespaceName)
            ? new XPathQName(namespaceName!, name.LocalName)
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
    }

    /// <summary>Checks the prefixes of the keyword names, and that no two of them expand to the same name.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="statics">The static context that binds the prefixes.</param>
    /// <param name="staticCall">Whether the call names a function, which no function takes when a name is given twice.</param>
    /// <exception cref="XPathException">XPST0081 for an unbound prefix, XPST0017 for a name given twice in a static call, XPST0003 in a dynamic one.</exception>
    public static void CheckKeywordNames(
        IReadOnlyList<Expression> arguments,
        XPathStaticContext statics,
        bool staticCall = false
    )
    {
        var names = new HashSet<XPathQName>();
        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i] is KeywordArgument keyword && !names.Add(KeywordName(keyword, statics)))
            {
                throw XPathErrors.Exception(
                    staticCall ? XPathErrorCodes.XPST0017 : XPathErrorCodes.XPST0003,
                    keyword.Location.Offset,
                    keyword.Location.Length
                );
            }
        }
    }

    // The keyword arguments come last (the parser enforces it); a placeholder cannot be mixed in.
    private static KeywordDynamicCallNode LowerKeywordDynamic(
        DynamicFunctionCall node,
        ExecutableNode function,
        LoweringContext context
    )
    {
        // The arguments of a dynamic call are positional in the grammar of XPath 4.0; a function reference cannot take a keyword.
        if (node.Function is NamedFunctionReference)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0003, node.Location.Offset, node.Location.Length);
        }

        var positional = new List<ExecutableNode>();
        CheckKeywordNames(node.Arguments, context.StaticContext);
        var names = new List<XPathQName>();
        var values = new List<ExecutableNode>();
        foreach (var argument in node.Arguments)
        {
            switch (argument)
            {
                case KeywordArgument { Value: ArgumentPlaceholder } keyword:
                    throw XPathErrors.Exception(
                        XPathErrorCodes.XPST0003,
                        keyword.Location.Offset,
                        keyword.Location.Length
                    );
                case KeywordArgument keyword:
                    names.Add(KeywordName(keyword, context.StaticContext));
                    values.Add(context.Lower(keyword.Value));
                    break;
                case ArgumentPlaceholder:
                    throw XPathErrors.Exception(
                        XPathErrorCodes.XPST0003,
                        argument.Location.Offset,
                        argument.Location.Length
                    );
                default:
                    positional.Add(context.Lower(argument));
                    break;
            }
        }

        return new KeywordDynamicCallNode(function, [.. positional], [.. names], [.. values], node.Location);
    }

    // XPath 4.0 keeps the name of the function that a partial application binds when the application leaves the signature as it is: every
    // argument is a placeholder. A partial application that fixes an argument has another signature and is anonymous, as it is in XPath 3.1 and lower.
    private static bool RetainsName(IReadOnlyList<Expression> arguments, LoweringContext context)
    {
        if (context.StaticContext.Version != XPathVersion.V40)
        {
            return false;
        }

        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i] is not ArgumentPlaceholder)
            {
                return false;
            }
        }

        return true;
    }

    private static ExecutableNode LowerDynamic(DynamicFunctionCall node, LoweringContext context)
    {
        var function = context.Lower(node.Function);
        if (HasKeyword(node.Arguments))
        {
            return LowerKeywordDynamic(node, function, context);
        }

        if (HasPlaceholder(node.Arguments))
        {
            return new PartialApplicationNode(
                function,
                LowerPartialArguments(node.Arguments, context),
                node.Location,
                RetainsName(node.Arguments, context),
                context.StaticContext.Version == XPathVersion.V40
            );
        }

        var arguments = new ExecutableNode[node.Arguments.Count];
        for (var i = 0; i < arguments.Length; i++)
        {
            arguments[i] = context.Lower(node.Arguments[i]);
        }

        return new DynamicCallNode(
            function,
            arguments,
            node.Location,
            context.StaticContext.Version == XPathVersion.V40
        );
    }

    private static ExecutableNode?[] LowerPartialArguments(IReadOnlyList<Expression> arguments, LoweringContext context)
    {
        var lowered = new ExecutableNode?[arguments.Count];
        for (var i = 0; i < lowered.Length; i++)
        {
            lowered[i] = arguments[i] is ArgumentPlaceholder ? null : context.Lower(arguments[i]);
        }

        return lowered;
    }

    private static FunctionItemNode LowerInline(InlineFunctionExpression node, LoweringContext context)
    {
        var count = node.Parameters.Count;
        var types = new SequenceTypeInfo[count];
        for (var i = 0; i < count; i++)
        {
            var declared = node.Parameters[i].Type;
            types[i] = declared is null
                ? SequenceTypeInfo.AnyItems
                : SequenceTypeInfo.Bind(declared, context.StaticContext);
        }

        var result = node.ReturnType is null
            ? SequenceTypeInfo.AnyItems
            : SequenceTypeInfo.Bind(node.ReturnType, context.StaticContext);

        // The frame opens before the parameters are declared, so a parameter is local to the function and is never captured.
        using var frame = context.BeginCapture();
        var names = new XPathQName[count];
        var scopes = new List<LoweringContext.VariableScope>(count);
        var seen = new HashSet<XPathQName>();
        try
        {
            for (var i = 0; i < count; i++)
            {
                var parameter = node.Parameters[i];
                scopes.Add(context.DeclareVariable(parameter.Name));
                names[i] = context.ResolveVariable(parameter.Name);
                if (!seen.Add(names[i]))
                {
                    throw XPathErrors.Exception(
                        XPathErrorCodes.XQST0039,
                        parameter.Location.Offset,
                        parameter.Location.Length
                    );
                }
            }

            var body = context.LowerMeasured(node.Body, out var bodyDepth);
            var plans = BindParameterPlans(node, context);
            var free = new XPathQName[frame.FreeNames.Count];
            var freeSlots = new int[free.Length];
            var next = 0;
            foreach (var entry in frame.FreeNames)
            {
                free[next] = entry.Key;
                freeSlots[next++] = entry.Value;
            }

            return new FunctionItemNode(
                new FunctionSignature(types, result),
                names,
                body,
                free,
                freeSlots,
                bodyDepth,
                NameFreeVariables(node.TokenSequence(), free, context),
                context.StaticContext
            )
            {
                Annotations = FunctionAnnotationResolver.Resolve(node.Annotations, context.StaticContext),
                ParameterPlans = plans,
                ResultPlan = StructuredPlan(node.ReturnType, context),
            };
        }
        finally
        {
            for (var i = 0; i < scopes.Count; i++)
            {
                scopes[i].Dispose();
            }
        }
    }

    // XPath 4.0, Coercion Rules: the members of an array, the entries of a map, and the fields of a record are converted one by one, which the function
    // conversion rules alone do not do. Only a parameter with such a type gets a plan, so every other parameter is converted as before.
    private static CoercionPlan?[]? BindParameterPlans(InlineFunctionExpression node, LoweringContext context)
    {
        CoercionPlan?[]? plans = null;
        for (var i = 0; i < node.Parameters.Count; i++)
        {
            var plan = StructuredPlan(node.Parameters[i].Type, context);
            if (plan is not null)
            {
                plans ??= new CoercionPlan?[node.Parameters.Count];
                plans[i] = plan;
            }
        }

        return plans;
    }

    private static CoercionPlan? StructuredPlan(SequenceType? declared, LoweringContext context)
    {
        if (declared is null || context.StaticContext.Version < XPathVersion.V40)
        {
            return null;
        }

        var plan = CoercionPlan.Create(declared, context.StaticContext);
        return plan.IsStructured ? plan : null;
    }

    // The name of a captured variable is replaced by its position among the free variables of the body, so that two function items that
    // only name their captured variables differently have the same form. A variable that the form cannot expand keeps its name.
    private static string? NameFreeVariables(string? form, XPathQName[] free, LoweringContext context)
    {
        if (form is null || free.Length == 0)
        {
            return form;
        }

        var positions = new Dictionary<XPathQName, int>(free.Length);
        for (var i = 0; i < free.Length; i++)
        {
            positions[free[i]] = i;
        }

        var result = new StringBuilder(form.Length);
        var start = 0;
        var afterDollar = false;
        while (start < form.Length)
        {
            var end = start + form.AsSpan(start).IndexOf('\u0001');
            var token = form.Substring(start, end - start);
            var index = -1;
            if (
                afterDollar
                && token.Length > 0
                && token[0] != '\u0002'
                && context.TryExpandWrittenVariable(token, out var name)
            )
            {
                index = positions.TryGetValue(name, out var position) ? position : -1;
            }

            afterDollar = string.Equals(token, "$", StringComparison.Ordinal);
            _ =
                index < 0
                    ? result.Append(token)
                    : result.Append('\u0003').Append(index.ToString(CultureInfo.InvariantCulture));
            _ = result.Append('\u0001');
            start = end + 1;
        }

        return result.ToString();
    }
}
