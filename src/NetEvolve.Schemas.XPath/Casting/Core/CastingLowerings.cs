namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The lowerings of this folder: <c>cast as</c> and <c>castable as</c>.</summary>
/// <remarks>
/// The target type is bound while lowering, so an unknown type name, an unbound prefix, or a type that cannot be a target is a static error of the whole expression.
/// The namespaces of the static context are handed to a cast whose target resolves the prefix of a lexical form (<c>xs:QName</c>); the language version decides whether
/// the operand may be cast from its lexical form (see <see cref="NamespacesFor"/>).
/// </remarks>
internal static class CastingLowerings
{
    /// <summary>Registers the lowerings of this folder over the default casting table.</summary>
    /// <param name="registry">The registry.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="registry"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">A node kind already has a lowering.</exception>
    public static void Register(LoweringRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        Register(registry, CastingCatalog.Default.Table);
    }

    /// <summary>Registers the lowerings of this folder over a casting table.</summary>
    /// <param name="registry">The registry.</param>
    /// <param name="table">The casting table.</param>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">A node kind already has a lowering.</exception>
    public static void Register(LoweringRegistry registry, CastingTable table)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(table);

        RegisterTyped(registry, table);
        registry.Register<CastExpression>(
            (node, context) =>
            {
                var casts = table.For(context.StaticContext);
                if (LabeledRecordTypes.TryResolve(node.Type.Name, context.StaticContext, out var record))
                {
                    return new LabeledRecordCastNode(
                        context.Lower(node.Operand),
                        record,
                        node.Type.AllowsEmpty,
                        node.Location,
                        castable: false
                    );
                }

                if (
                    TryLowerDeclaredChoice(node.Type, node.Operand, node.Location, context, table, false, out var typed)
                )
                {
                    return typed;
                }

                // XPath 4.0: xs:error has no value, so there is nothing to cast to.
                if (ItemTypeMatcher.IsErrorName(node.Type.Name, context.StaticContext))
                {
                    return new ErrorCastNode(
                        context.Lower(node.Operand),
                        node.Type.AllowsEmpty,
                        castable: false,
                        node.Location
                    );
                }

                if (CastTargetResolver.IsNumeric(node.Type, context.StaticContext))
                {
                    return new CastNode(
                        context.Lower(node.Operand),
                        XdmTypeId.XsDouble,
                        node.Type.AllowsEmpty,
                        casts,
                        node.Location,
                        numeric: true
                    );
                }

                var target = CastTargetResolver.Resolve(node.Type, context.StaticContext, casts, out var user);
                return new CastNode(
                    context.Lower(node.Operand),
                    target,
                    node.Type.AllowsEmpty,
                    casts,
                    node.Location,
                    NamespacesFor(node.Operand, context.StaticContext, table, target, user),
                    user
                );
            }
        );
        registry.Register<CastableExpression>(
            (node, context) =>
            {
                var casts = table.For(context.StaticContext);
                if (LabeledRecordTypes.TryResolve(node.Type.Name, context.StaticContext, out var record))
                {
                    return new LabeledRecordCastNode(
                        context.Lower(node.Operand),
                        record,
                        node.Type.AllowsEmpty,
                        node.Location,
                        castable: true
                    );
                }

                if (TryLowerDeclaredChoice(node.Type, node.Operand, node.Location, context, table, true, out var typed))
                {
                    return typed;
                }

                // XPath 4.0: xs:error has no value, so there is nothing to cast to.
                if (ItemTypeMatcher.IsErrorName(node.Type.Name, context.StaticContext))
                {
                    return new ErrorCastNode(
                        context.Lower(node.Operand),
                        node.Type.AllowsEmpty,
                        castable: true,
                        node.Location
                    );
                }

                if (CastTargetResolver.IsNumeric(node.Type, context.StaticContext))
                {
                    return new CastableNode(
                        context.Lower(node.Operand),
                        XdmTypeId.XsDouble,
                        node.Type.AllowsEmpty,
                        casts,
                        numeric: true,
                        atomizationErrorIsFalse: context.StaticContext.Version >= XPathVersion.V40
                    );
                }

                var target = CastTargetResolver.Resolve(node.Type, context.StaticContext, casts, out var user);
                return new CastableNode(
                    context.Lower(node.Operand),
                    target,
                    node.Type.AllowsEmpty,
                    casts,
                    NamespacesFor(node.Operand, context.StaticContext, table, target, user),
                    user,
                    atomizationErrorIsFalse: context.StaticContext.Version >= XPathVersion.V40
                );
            }
        );
    }

    // XPath 4.0: a declared item type name whose definition is an enumeration or a choice is cast like the type written in full.
    private static bool TryLowerDeclaredChoice(
        SingleType type,
        Expression operand,
        SourceSpan location,
        LoweringContext context,
        CastingTable table,
        bool castable,
        out ExecutableNode node
    )
    {
        node = null!;
        var named = new AtomicType(type.Location, type.Name);
        if (NamedItemTypes.Expand(named, context.StaticContext, out _) is not (EnumerationType or ChoiceItemType))
        {
            return false;
        }

        node = new TypedCastNode(
            context.Lower(operand),
            TypedCastPlan.Create(named, operand, context.StaticContext, table.For(context.StaticContext)),
            type.AllowsEmpty,
            castable,
            location
        );
        return true;
    }

    // XPath 4.0: a choice, enumeration, record, map, or array type as the target.
    private static void RegisterTyped(LoweringRegistry registry, CastingTable table)
    {
        registry.Register<TypedCastExpression>(
            (node, context) =>
                new TypedCastNode(
                    context.Lower(node.Operand),
                    TypedCastPlan.Create(
                        node.Target,
                        node.Operand,
                        context.StaticContext,
                        table.For(context.StaticContext)
                    ),
                    node.AllowsEmpty,
                    castable: false,
                    node.Location
                )
        );
        registry.Register<TypedCastableExpression>(
            (node, context) =>
                new TypedCastNode(
                    context.Lower(node.Operand),
                    TypedCastPlan.Create(
                        node.Target,
                        node.Operand,
                        context.StaticContext,
                        table.For(context.StaticContext)
                    ),
                    node.AllowsEmpty,
                    castable: true,
                    node.Location
                )
        );
    }

    /// <summary>Gets the namespaces for the cast of an operand to a target type.</summary>
    /// <param name="operand">The operand of the cast.</param>
    /// <param name="statics">The static context.</param>
    /// <param name="table">The casting table.</param>
    /// <param name="target">The target type.</param>
    /// <param name="user">The cast to a type of a schema provider, <see langword="null"/> for a built-in target; it decides when it is given.</param>
    /// <returns>
    /// <see langword="null"/> when the cast does not depend on the namespaces, and when XPath 2.0 does not let the operand be cast from its lexical form:
    /// there only a string literal is cast to <c>xs:QName</c> (Functions and Operators, 17.1.1), so any other string or untyped operand is XPTY0004.
    /// XPath 3.0 and 3.1 cast any string or untyped value against the namespaces of the static context. Otherwise the namespaces of the static context.
    /// </returns>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    internal static INamespaceContext? NamespacesFor(
        Expression operand,
        XPathStaticContext statics,
        CastingTable table,
        XdmTypeId target,
        SchemaTypeCast? user = null
    )
    {
        ArgumentNullException.ThrowIfNull(operand);
        ArgumentNullException.ThrowIfNull(statics);
        ArgumentNullException.ThrowIfNull(table);

        if (!(user?.IsNamespaceSensitive() ?? table.IsNamespaceSensitive(target)))
        {
            return null;
        }

        return statics.Version == XPathVersion.V20 && !IsStringLiteral(operand)
            ? null
            : new StaticNamespaceContext(statics);
    }

    // A string literal, also when parenthesized: the parentheses do not change the value.
    private static bool IsStringLiteral(Expression operand)
    {
        var current = operand;
        while (current is ParenthesizedExpression { Inner: { } inner })
        {
            current = inner;
        }

        return current is StringLiteral;
    }
}
