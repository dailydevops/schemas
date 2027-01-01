namespace NetEvolve.Schemas.XPath.Evaluation.Flow;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.Xml.Datatypes.Floating;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The registration file of this folder: the lowerings of the literals, the variable reference, the parenthesized expression, the comma
/// operator, the range expression, <see langword="and"/> and <see langword="or"/>, the conditional expression, and the <see langword="for"/>, <c>some</c>, and
/// <c>every</c> expressions.
/// </summary>
/// <remarks>
/// <para>
/// A literal is parsed while the expression is lowered, by the datatype layer of the library, so every target framework reads the same
/// value; an integer is an <c>xs:integer</c> of any width, a form with a point is an <c>xs:decimal</c>, and a form with an exponent is
/// an <c>xs:double</c>. Limitation: a literal that the datatype layer cannot take (more digits than its cap) is a static error, FOAR0002.
/// </para>
/// <para>
/// An expression with several range variables is lowered as a chain: <c>for $a in A, $b in B return R</c> becomes
/// <c>for $a in A return (for $b in B return R)</c>, which keeps the scope of each variable exact (a source sees the variables before
/// it, not its own) and makes every variable one level of the tree, so the recursion depth limit bounds the number of variables.
/// </para>
/// </remarks>
internal static class FlowLowerings
{
    /// <summary>Registers the lowerings of this folder.</summary>
    /// <param name="registry">The registry.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="registry"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">A node kind already has a lowering.</exception>
    public static void Register(LoweringRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.Register<IntegerLiteral>(
            static (node, _) => SmallInteger(node.Lexeme) ?? Constant(ParseInteger(node))
        );
        registry.Register<DecimalLiteral>(static (node, _) => Constant(ParseDecimal(node)));
        registry.Register<DoubleLiteral>(static (node, _) => Constant(ParseDouble(node)));
        registry.Register<StringLiteral>(
            static (node, _) => node.Value.Length == 0 ? EmptyString : Constant(XdmItem.FromString(node.Value))
        );
        registry.Register<QNameLiteral>(static (node, context) => LowerQNameLiteral(node, context));
        registry.Register<ParenthesizedExpression>(
            static (node, context) =>
                node.Inner is null ? new ConstantNode(XdmSequence.Empty) : context.Lower(node.Inner)
        );
        registry.Register<VariableReference>(
            static (node, context) =>
            {
                var name = context.ResolveVariable(node.Name, out var hostSlot);

                // The body of an inline function reads the closure, which is bound by name, so it keeps the name.
                return hostSlot >= 0 && !context.InCapture ? new HostVariableNode(hostSlot) : new VariableNode(name);
            }
        );
        registry.Register<SequenceExpression>(static (node, context) => LowerSequence(node, context));
        registry.Register<RangeExpression>(
            static (node, context) => new RangeNode(context.Lower(node.From), context.Lower(node.To), node.Location)
        );
        registry.Register<LogicalExpression>(
            static (node, context) =>
                new LogicalNode(node.Operator, context.Lower(node.Left), context.Lower(node.Right))
        );
        registry.Register<IfExpression>(
            static (node, context) =>
                new IfNode(context.Lower(node.Condition), context.Lower(node.Then), context.Lower(node.Else))
        );
        registry.Register<ForExpression>(static (node, context) => LowerFor(node, context));
        registry.Register<QuantifiedExpression>(static (node, context) => LowerQuantified(node, context));
    }

    // A prefixed name is expanded with the statically known namespaces (XPST0081 when the prefix is unbound); an unprefixed
    // name is in no namespace, which also holds for a marked name.
    private static ConstantNode LowerQNameLiteral(QNameLiteral node, LoweringContext context)
    {
        var name = node.Name;
        var namespaceName = name.NamespaceUri;
        if (
            namespaceName is null
            && name.Prefix is not null
            && !context.StaticContext.TryResolveNamespace(name.Prefix, out namespaceName)
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
        }

        var expanded = new XsdQName(string.IsNullOrEmpty(namespaceName) ? null : namespaceName, name.LocalName);
        return Constant(XdmItem.FromQName(new XdmQName(expanded, name.Prefix)));
    }

    private static ConstantNode Constant(in XdmItem item) => new(XdmSequence.Create(item));

    // The constants of the small integers (the numbers of a position or a comparison) and of the empty string are shared: a constant has no
    // state, and an entry is created on first use, by whichever thread comes first.
    private static readonly ConstantNode?[] SmallIntegers = new ConstantNode?[100];
    private static readonly ConstantNode EmptyString = Constant(XdmItem.FromString(string.Empty));

    // The constant of an integer literal of one or two digits, null for any other lexeme.
    private static ConstantNode? SmallInteger(string lexeme)
    {
        if (lexeme.Length is 0 or > 2)
        {
            return null;
        }

        var value = 0;
        foreach (var digit in lexeme)
        {
            if (digit is < '0' or > '9')
            {
                return null;
            }

            value = (value * 10) + (digit - '0');
        }

        return Volatile.Read(ref SmallIntegers[value])
            ?? Interlocked.CompareExchange(ref SmallIntegers[value], Constant(XdmItem.FromInteger(value)), null)
            ?? SmallIntegers[value];
    }

    internal static XdmItem ParseInteger(IntegerLiteral node)
    {
        var parsed = XsdDecimal.Parse(node.Lexeme.AsSpan());
        if (parsed.Success)
        {
            var integer = DecimalArithmetic.ToBigInteger(parsed.Value);
            if (integer.Success)
            {
                return XdmItem.FromBigInteger(integer.Value);
            }
        }

        throw Overflow(node);
    }

    internal static XdmItem ParseDecimal(DecimalLiteral node)
    {
        var parsed = XsdDecimal.Parse(node.Lexeme.AsSpan());
        return parsed.Success ? XdmItem.FromDecimal(parsed.Value) : throw Overflow(node);
    }

    internal static XdmItem ParseDouble(DoubleLiteral node)
    {
        var parsed = XsdFloatingPoint.ParseDouble(node.Lexeme.AsSpan(), XsdVersion.V10);
        return parsed.Success ? XdmItem.FromDouble(parsed.Value) : throw Overflow(node);
    }

    private static XPathException Overflow(Expression node) =>
        XPathErrors.Exception(XPathErrorCodes.FOAR0002, node.Location.Offset, node.Location.Length);

    private static SequenceNode LowerSequence(SequenceExpression node, LoweringContext context)
    {
        var items = new ExecutableNode[node.Items.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = context.Lower(node.Items[i]);
        }

        return new SequenceNode(items, node.Location);
    }

    private static ForNode LowerFor(ForExpression node, LoweringContext context)
    {
        var binding = node.Bindings[0];
        var source = context.Lower(binding.Source);
        var itemType = LowerBindingType(binding, context);
        using var scope = context.DeclareVariable(binding.Name);
        var name = context.ResolveVariable(binding.Name);

        // The position variable is declared after the range variable, so neither is visible in the source.
        using var positionScope = binding.Position is null
            ? null
            : (IDisposable)context.DeclareVariable(binding.Position);
        XPathQName? position = binding.Position is null ? null : context.ResolveVariable(binding.Position);

        // XPath 4.0: the value variable of "for key $k value $v" and its position variable follow the key variable.
        StructuredBinding? structured = null;
        using var valueScope = binding.ValueName is null
            ? null
            : (IDisposable)context.DeclareVariable(binding.ValueName);
        using var valuePositionScope = binding.ValuePosition is null
            ? null
            : (IDisposable)context.DeclareVariable(binding.ValuePosition);
        RequireDistinctNames(binding, context);
        if (binding.Kind is { } kind)
        {
            structured = new StructuredBinding(
                kind,
                binding.ValueName is null ? null : context.ResolveVariable(binding.ValueName),
                binding.ValueType is null ? null : SequenceTypeMatcher.Create(binding.ValueType, context.StaticContext),
                binding.ValuePosition is null ? null : context.ResolveVariable(binding.ValuePosition),
                LowerBindingCoercion(binding, context),
                LowerValueCoercion(binding, context)
            );
        }

        var body =
            node.Bindings.Count == 1
                ? context.Lower(node.Return)
                : context.Lower(new ForExpression(node.Location, Tail(node.Bindings), node.Return));
        var coercion = structured is null ? LowerBindingCoercion(binding, context) : null;
        return new ForNode(
            name,
            source,
            body,
            node.Location,
            position,
            itemType,
            binding.Location,
            structured,
            coercion
        );
    }

    // XPath 4.0: the variables of one for binding have distinct expanded names (XQST0089); all of them are declared here.
    private static void RequireDistinctNames(VariableBinding binding, LoweringContext context)
    {
        QualifiedName?[] declared = [binding.Name, binding.Position, binding.ValueName, binding.ValuePosition];
        for (var i = 1; i < declared.Length; i++)
        {
            for (var j = 0; j < i; j++)
            {
                if (
                    declared[i] is { } left
                    && declared[j] is { } right
                    && context.ResolveVariable(left).Equals(context.ResolveVariable(right))
                )
                {
                    throw XPathErrors.Exception(
                        XPathErrorCodes.XQST0089,
                        binding.Location.Offset,
                        binding.Location.Length
                    );
                }
            }
        }
    }

    private static QuantifiedNode LowerQuantified(QuantifiedExpression node, LoweringContext context)
    {
        var binding = node.Bindings[0];
        var source = context.Lower(binding.Source);
        var itemType = LowerBindingType(binding, context);
        using var scope = context.DeclareVariable(binding.Name);
        var name = context.ResolveVariable(binding.Name);
        var body =
            node.Bindings.Count == 1
                ? context.Lower(node.Satisfies)
                : context.Lower(
                    new QuantifiedExpression(node.Location, node.Quantifier, Tail(node.Bindings), node.Satisfies)
                );
        return new QuantifiedNode(
            node.Quantifier,
            name,
            source,
            body,
            itemType,
            binding.Location,
            LowerBindingCoercion(binding, context)
        );
    }

    // The declared type of a binding of XPath 4.0 (VarNameAndType), bound while lowering like the type of an instance of expression.
    internal static SequenceTypeMatcher? LowerBindingType(VariableBinding binding, LoweringContext context) =>
        binding.Type is null ? null : SequenceTypeMatcher.Create(binding.Type, context.StaticContext);

    // XPath 4.0 and XQuery 4.0: the declared type of a range variable applies the coercion rules to each item; earlier versions only match.
    internal static CoercionPlan? LowerBindingCoercion(VariableBinding binding, LoweringContext context) =>
        binding.Type is null || context.StaticContext.Version != XPathVersion.V40
            ? null
            : CoercionPlan.Create(binding.Type, context.StaticContext);

    // XPath 4.0 and XQuery 4.0: the declared type of the value variable of "for key $k value $v as T" applies the coercion rules as well.
    internal static CoercionPlan? LowerValueCoercion(VariableBinding binding, LoweringContext context) =>
        binding.ValueType is null || context.StaticContext.Version != XPathVersion.V40
            ? null
            : CoercionPlan.Create(binding.ValueType, context.StaticContext);

    // The bindings after the first one; the chain of nodes is built from them one level at a time.
    private static List<VariableBinding> Tail(IReadOnlyList<VariableBinding> bindings)
    {
        var tail = new List<VariableBinding>(bindings.Count - 1);
        for (var i = 1; i < bindings.Count; i++)
        {
            tail.Add(bindings[i]);
        }

        return tail;
    }
}
