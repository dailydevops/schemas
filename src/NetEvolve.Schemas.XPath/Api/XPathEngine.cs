namespace NetEvolve.Schemas.XPath.Api;

using System;
using System.Collections.Concurrent;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compatibility;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Arrays;
using NetEvolve.Schemas.XPath.Evaluation.Arrow;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Evaluation.Construction;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.Flow30;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Evaluation.Lookup;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Formatting.Numbers;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Functions.Numerics;
using NetEvolve.Schemas.XPath.Functions.Regex;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The composition root of the package: it fills the operator tables, registers the lowerings of every folder, binds a function call
/// over the host functions of the static context and the built-in catalog, and compiles an expression. The registry and the tables
/// are filled once and read only afterwards, so concurrent compilations share them.
/// </summary>
/// <remarks>
/// Limitations: only XPath 2.0 is enabled, so a static context of another version is rejected with <see cref="VersionNotEnabled"/>
/// (design #123, AP10). The prefixes <c>xml</c>, <c>xs</c>, <c>xsi</c>, <c>fn</c> and <c>local</c> are predeclared by
/// <see cref="XPathStaticContext.Default"/> (XPath 2.0, 2.1.1); a caller declares any other. The public API compiles under every host slot and no host flag; the internal overload takes both.
/// </remarks>
internal static class XPathEngine
{
    /// <summary>The engine code of a static context whose language version is not enabled.</summary>
    internal static readonly XPathErrorCode VersionNotEnabled = new(XPathLimitErrors.EngineNamespace, "XP0001");

    /// <summary>
    /// The host slots that the public API treats as provided: a function that needs a slot is visible, and finds the slot unset at run
    /// time (XPDY0002) when the caller did not set it. A host flag such as <see cref="XPathHostRequirements.Xslt20Host"/> is not a slot.
    /// </summary>
    internal const XPathHostRequirements AllSlots =
        XPathHostRequirements.CurrentItem
        | XPathHostRequirements.CurrentGroup
        | XPathHostRequirements.RegexGroups
        | XPathHostRequirements.DecimalFormats
        | XPathHostRequirements.Keys;

    // The nodes of position(), last(), true(), and false() have no state, so every expression shares one of each.
    private static readonly FocusPositionNode PositionNode = new();
    private static readonly FocusSizeNode SizeNode = new();
    private static readonly ConstantNode TrueNode = new(XdmSequence.Create(XdmItem.FromBoolean(true)));
    private static readonly ConstantNode FalseNode = new(XdmSequence.Create(XdmItem.FromBoolean(false)));

    private static readonly ArithmeticOperatorTable Arithmetic = CreateArithmetic(unboundedTemporal: false);
    private static readonly ArithmeticOperatorTable UnboundedArithmetic = CreateArithmetic(unboundedTemporal: true);

    // XPath 4.0 also multiplies and divides an xs:duration by a number.
    private static readonly ArithmeticOperatorTable Arithmetic40 = CreateArithmetic(
        unboundedTemporal: false,
        scaledDurations: true
    );
    private static readonly ArithmeticOperatorTable UnboundedArithmetic40 = CreateArithmetic(
        unboundedTemporal: true,
        scaledDurations: true
    );
    internal static readonly ComparisonOperatorTable Comparison = CreateComparison(binaryOrdering: true);

    // XPath 2.0 and 3.0 raise XPTY0004 for the ordering of the binary types; only XPath 3.1 orders them.
    private static readonly ComparisonOperatorTable ComparisonBefore31 = CreateComparison(binaryOrdering: false);

    // XPath 4.0 compares numbers of different types by their exact values and a hexBinary with a base64Binary.
    internal static readonly ComparisonOperatorTable ComparisonV40 = CreateComparison(
        binaryOrdering: true,
        xpath40: true
    );
    private static readonly LoweringRegistry DefaultRegistry = CreateRegistry(AllSlots);

    // One registry per host flag combination instead of one per compilation: building it allocates a dictionary and a delegate per lowering.
    private static readonly ConcurrentDictionary<XPathHostRequirements, LoweringRegistry> HostRegistries = new();

    /// <summary>Compiles an expression without throwing for static errors.</summary>
    /// <param name="text">The expression text.</param>
    /// <param name="source">The expression text as a string, kept by the compiled expression.</param>
    /// <param name="context">The static context, <see langword="null"/> for <see cref="XPathStaticContext.Default"/>.</param>
    /// <param name="activeHost">The host slots and flags that the host provides.</param>
    /// <param name="optimizations">The rewrites of the optimization stage; every rewrite by default, a test switches some off.</param>
    /// <param name="allowXPath3">Whether a static context of XPath 3.0 or 3.1 is compiled; only a host inside the assembly group asks for it.</param>
    /// <returns>The compiled expression, or the diagnostic.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    internal static XPathCompileResult TryCompile(
        ReadOnlySpan<char> text,
        string source,
        XPathStaticContext? context,
        XPathHostRequirements activeHost,
        XPathOptimizations optimizations = XPathOptimizations.All,
        bool allowXPath3 = false
    ) => TryCompile(text, source, context, activeHost, out _, optimizations, allowXPath3);

    /// <summary>Compiles an expression without throwing for static errors and returns the parse tree for a host that reads it.</summary>
    /// <param name="text">The expression text.</param>
    /// <param name="source">The expression text as a string, kept by the compiled expression.</param>
    /// <param name="context">The static context, <see langword="null"/> for <see cref="XPathStaticContext.Default"/>.</param>
    /// <param name="activeHost">The host slots and flags that the host provides.</param>
    /// <param name="syntax">The parse tree; <see langword="null"/> when the text does not parse.</param>
    /// <param name="optimizations">The rewrites of the optimization stage.</param>
    /// <param name="allowXPath3">Whether a static context of XPath 3.0 or 3.1 is compiled.</param>
    /// <returns>The compiled expression, or the diagnostic.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    internal static XPathCompileResult TryCompile(
        ReadOnlySpan<char> text,
        string source,
        XPathStaticContext? context,
        XPathHostRequirements activeHost,
        out Expression? syntax,
        XPathOptimizations optimizations = XPathOptimizations.All,
        bool allowXPath3 = false
    )
    {
        ArgumentNullException.ThrowIfNull(source);
        syntax = null;

        context ??= XPathStaticContext.Default;
        if (context.Version != XPathVersion.V20 && !allowXPath3)
        {
            return new XPathCompileResult(
                null,
                new XPathDiagnostic(
                    VersionNotEnabled,
                    XPathErrorKind.Engine,
                    $"The language version {context.Version} is not enabled; only XPath 2.0 is.",
                    -1,
                    0
                )
            );
        }

        if (!XPathParser.TryParse(text, context.Version, context.MaxRecursionDepth, out syntax, out var diagnostic))
        {
            return new XPathCompileResult(null, diagnostic);
        }

        var registry =
            activeHost == AllSlots
                ? DefaultRegistry
                : HostRegistries.GetOrAdd(activeHost, static host => CreateRegistry(host));
        return ExpressionCompiler.TryCompile(
            syntax!,
            source,
            context,
            registry,
            out var compiled,
            out diagnostic,
            context.HasRecursionDepth ? XPathLimits.Default.WithMaxRecursionDepth(context.MaxRecursionDepth) : null,
            optimizations
        )
            ? new XPathCompileResult(new XPathExpression(compiled!, context.UnboundedTemporal), default)
            : new XPathCompileResult(null, diagnostic);
    }

    /// <summary>Creates the registry of the lowerings for the host slots that the host provides.</summary>
    /// <param name="activeHost">The host slots and flags that the host provides.</param>
    /// <returns>The registry.</returns>
    internal static LoweringRegistry CreateRegistry(XPathHostRequirements activeHost)
    {
        var registry = new LoweringRegistry();
        FlowLowerings.Register(registry);
        Flow30Lowerings.Register(registry);
        ArrowLowerings.Register(registry);
        PathLowerings.Register(registry);
        SequenceTypeLowerings.Register(registry);
        CastingLowerings.Register(registry);
        ArithmeticLowerings.Register(registry, Arithmetic, UnboundedArithmetic, Arithmetic40, UnboundedArithmetic40);
        ComparisonLowerings.Register(registry, Comparison, ComparisonBefore31, ComparisonV40);
        FunctionItemLowerings.Register(registry, activeHost);
        ArrayLowerings.Register(registry);
        LookupLowerings.Register(registry);
        ComputedNodeConstructorLowering.Register(registry);
        registry.Register<MapConstructor>(
            static (node, context) => Functions.Maps.MapConstructorNode.Lower(node, context)
        );
        registry.Register<FunctionCall>((node, context) => LowerCall(node, context, activeHost));
        return registry;
    }

    private static ArithmeticOperatorTable CreateArithmetic(bool unboundedTemporal, bool scaledDurations = false)
    {
        var table = new ArithmeticOperatorTable();
        NumericOperators.Register(table);
        TemporalOperators.Register(table, unboundedTemporal, scaledDurations);
        return table;
    }

    private static ComparisonOperatorTable CreateComparison(bool binaryOrdering, bool xpath40 = false)
    {
        var table = new ComparisonOperatorTable(xpath40);
        ComparisonOperators.Register(table, binaryOrdering, xpath40);
        TemporalOperators.Register(table);
        if (xpath40)
        {
            // XPath 4.0 orders every type (a value comparison is defined by fn:compare): QNames, Gregorian values, and durations.
            Xpath4ComparisonOperators.Register(table);
            TemporalOperators.RegisterOrdering(table);
        }

        return table;
    }

    // The host functions of the static context come first, the later layer winning, then the built-in catalog (design #123, #168).
    private static ExecutableNode LowerCall(
        FunctionCall node,
        LoweringContext context,
        XPathHostRequirements activeHost
    )
    {
        var statics = context.StaticContext;
        XPathFunction? named = null;
        var keywordsInOrder = true;
        int[]? openOrder = null;
        if (FunctionItemLowerings.HasKeyword(node.Arguments))
        {
            FunctionItemLowerings.CheckKeywordNames(node.Arguments, statics, staticCall: true);
            // A function that knows its parameter names (a stylesheet function) binds the keywords itself; any other goes by its table.
            if (KeywordCalls.TryBindNamed(node, context, activeHost, out var positional, out var bound, out openOrder))
            {
                node = positional;
                named = bound;
            }
            else
            {
                var rewritten = KeywordCalls.ToPositional(node, context, activeHost, out keywordsInOrder);
                if (rewritten is not FunctionCall call)
                {
                    return context.Lower(rewritten);
                }

                node = call;
            }
        }

        var arity = node.Arguments.Count;
        var function = named ?? FunctionItemLowerings.Resolve(node.Name, arity, node.Location, context, activeHost);
        context.References?.Add(function);

        // A placeholder makes the call a partial function application: the result is a function item (XPath 3.0, 3.1.8).
        if (FunctionItemLowerings.HasPlaceholder(node.Arguments))
        {
            return FunctionItemLowerings.LowerPartial(node, function, context, keywordsInOrder, openOrder);
        }

        var arguments = new ExecutableNode[arity];
        for (var i = 0; i < arity; i++)
        {
            arguments[i] = context.Lower(node.Arguments[i]);
        }

        // A literal that cannot convert to an explicitly declared parameter type fails before any other argument is evaluated, so a
        // wrong options argument is reported as XPTY0004 and not hidden behind a dynamic error of an earlier argument.
        for (var i = 0; i < arity; i++)
        {
            if (
                function.DeclaredParameter(i) is { } declared
                && StaticTypeInferrer.IsLiteralTypeError(
                    StaticTypeEnvironment.Create(statics),
                    node.Arguments[i],
                    declared
                )
            )
            {
                throw XPathErrors.Exception(
                    XPathErrorCodes.XPTY0004,
                    node.Arguments[i].Location.Offset,
                    node.Arguments[i].Location.Length
                );
            }
        }

        // The built-in focus and constant functions need no call protocol; a host function of the same name is a HostFunctionAdapter and never matches.
        switch (function)
        {
            case PositionFunction when arity == 0:
                return PositionNode;
            case LastFunction when arity == 0:
                return SizeNode;
            case TrueFunction when arity == 0:
                return TrueNode;
            case FalseFunction when arity == 0:
                return FalseNode;
        }

        // A constructor function resolves the prefix of a lexical QName against the static context, as cast as does (#644).
        if (function is ConstructorFunction constructor && arity == 1)
        {
            function = constructor.BindTo(node.Arguments[0], statics);
        }

        // The zero-argument constructor function of XPath 4.0 resolves a lexical QName against the static context as well.
        if (function is ContextConstructorFunction contextConstructor)
        {
            function = contextConstructor.BindTo(statics);
        }

        // format-number resolves a prefix of its decimal format name with the namespaces of the static context, and reads the picture under the rules of the version.
        if (function is FormatNumberFunction formatNumber)
        {
            function = formatNumber.BindTo(statics);
        }

        // A literal pattern (and literal flags) of a built-in regex function is compiled once, here; an invalid one keeps the plain call,
        // so the error stays a dynamic error of the evaluation (FORX0001, FORX0002).
        if (
            !statics.XPath10Compatibility
            && function is BoundRegexFunction regex
            && BindRegex(regex, arguments) is { } operations
        )
        {
            return new BoundRegexCallNode(regex, arguments, operations);
        }

        // In XPath 1.0 compatibility mode the node of the mode converts the arguments first (XPath 2.0, 3.1.5).
        // A call whose parameters are all sequences keeps the plain node: the conversion changes nothing, and the rewrites of the optimizer match it.
        return statics.XPath10Compatibility && TakesSingleItem(function, arity)
            ? new CompatibilityCallNode(function, arguments)
            : new CallNode(function, arguments);
    }

    // The operations of a literal pattern and literal flags, or null when either is computed or the compilation fails.
    private static RegexOperations? BindRegex(BoundRegexFunction function, ExecutableNode[] arguments)
    {
        var flagsIndex = function.MaxArity - 1;
        var flags = string.Empty;
        if (
            arguments.Length < 2
            || arguments[1] is not ConstantNode { Value: { Count: 1 } pattern }
            || !pattern[0].TryGetString(out var text)
        )
        {
            return null;
        }

        if (arguments.Length > flagsIndex)
        {
            // XPath 4.0: the empty sequence stands for no flags.
            if (arguments[flagsIndex] is ConstantNode { Value: { Count: 0 } } && function.IsXPath40)
            {
                flags = string.Empty;
            }
            else if (
                arguments[flagsIndex] is not ConstantNode { Value: { Count: 1 } literal }
                || !literal[0].TryGetString(out flags)
            )
            {
                return null;
            }
        }

        try
        {
            return function.Compile(text!, flags!);
        }
        catch (XPathException)
        {
            return null;
        }
    }

    // CompatibilityFunctionConversion.Convert is the identity for every occurrence but one item and an optional item.
    private static bool TakesSingleItem(XPathFunction function, int arity)
    {
        for (var i = 0; i < arity; i++)
        {
            if (function.ParameterTypeAt(i).Occurrence is Occurrence.ExactlyOne or Occurrence.ZeroOrOne)
            {
                return true;
            }
        }

        return false;
    }
}
