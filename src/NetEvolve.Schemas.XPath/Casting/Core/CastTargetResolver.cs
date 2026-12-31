namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Binds the target type of <c>cast as</c> and <c>castable as</c> while lowering, so that every static error is raised at compile time.</summary>
/// <remarks>
/// A built-in atomic type that the casting table has no row for is rejected with XPST0051 and a message that names it; every built-in atomic
/// type has its rows. <c>xs:dateTimeStamp</c> is not a type of XPath 2.0 and 3.0, which the binder of the item types rejects with XPST0051. A user-defined
/// type is XPST0051 unless the static context has a schema provider that defines it as an atomic, list, or union type whose component types are in scope (DEF-40, #52).
/// </remarks>
internal static class CastTargetResolver
{
    /// <summary>Tells whether the target type is the union type <c>xs:numeric</c>, which has no type id and is cast by <see cref="NumericCast"/>.</summary>
    /// <param name="type">The single type of the expression.</param>
    /// <param name="context">The static context that resolves prefixes and the default namespace.</param>
    /// <returns><see langword="true"/> for <c>xs:numeric</c> in XPath 3.1; before it the name is not a type and <see cref="Resolve"/> rejects it.</returns>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static bool IsNumeric(SingleType type, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(context);

        return !ItemTypeMatcher.TryResolveBuiltInList(type.Name, context, CastingCatalog.Default.Table, out _)
            && BindTarget(type.Name, context).IsNumeric;
    }

    // XQuery 3.0 and 3.1: a name that is no simple type in scope is XQST0052, and xs:anySimpleType is XPST0080, as the abstract types are.
    // XQuery 4.0 does so for the built-in non-atomic types only, because an unknown name may be a record or item type there; the other hosts keep XPST0051.
    private static ItemTypeMatcher BindTarget(QualifiedName name, XPathStaticContext context)
    {
        try
        {
            return ItemTypeMatcher.Bind(new AtomicType(name.Location, name), context);
        }
        catch (XPathException exception)
            when (context.UndeclaredNodeTypeNames
                && exception.Diagnostic.QName == XPathErrorCodes.XPST0051
                && (
                    context.Version is XPathVersion.V30 or XPathVersion.V31
                    || (context.Version == XPathVersion.V40 && IsNonAtomicBuiltIn(name, context))
                )
            )
        {
            throw XPathErrors.Exception(
                ItemTypeMatcher.IsBuiltInType(name, context, "anySimpleType")
                    ? XPathErrorCodes.XPST0080
                    : XPathErrorCodes.XQST0052,
                name.Location.Offset,
                name.Location.Length
            );
        }
    }

    private static bool IsNonAtomicBuiltIn(QualifiedName name, XPathStaticContext context) =>
        ItemTypeMatcher.IsBuiltInType(name, context, "anySimpleType")
        || ItemTypeMatcher.IsBuiltInType(name, context, "anyType")
        || ItemTypeMatcher.IsBuiltInType(name, context, "untyped");

    /// <summary>Resolves the target type.</summary>
    /// <param name="type">The single type of the expression.</param>
    /// <param name="context">The static context that resolves prefixes and the default namespace.</param>
    /// <param name="table">The casting table.</param>
    /// <param name="user">The cast of a user-defined type of the schema provider (atomic, list, or union), <see langword="null"/> for a built-in type.</param>
    /// <returns>The type, a target of a row of the table or a user-defined type.</returns>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), the name is not an atomic built-in type or has no row yet (XPST0051), or it is <c>xs:anyAtomicType</c> or <c>xs:NOTATION</c> (XPST0080).</exception>
    public static XdmTypeId Resolve(
        SingleType type,
        XPathStaticContext context,
        CastingTable table,
        out SchemaTypeCast? user
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(table);

        var name = type.Name;
        user = null;

        // A list or union type of the schema provider has no handle; its cast carries everything, and the target is a placeholder.
        if (
            ItemTypeMatcher.TryResolveBuiltInList(name, context, table, out var structured)
            || ItemTypeMatcher.TryResolveStructured(name, context, table, out structured)
        )
        {
            user = structured;
            return XdmTypes.Get("anySimpleType");
        }

        // The binder of the item types reports an unbound prefix, a name that is not an atomic built-in type, and a version-gated type.
        var id = BindTarget(name, context).Type;
        if (
            id == XdmTypes.Get("anyAtomicType")
            || (
                XdmTypes.TryGet(XdmTypes.SchemaNamespace, "NOTATION", out var notation)
                && XdmTypes.IsDerivedFrom(id, notation)
            )
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0080, name.Location.Offset, name.Location.Length);
        }

        // An atomic type of the schema provider casts through its nearest built-in ancestor, which must have rows.
        if (id.Value >= XdmUserTypes.FirstHandle && table.IsTarget(XdmUserTypes.BuiltInAncestor(id)))
        {
            _ = ItemTypeMatcher.TryResolveUser(name, context, out _, out var view);
            user = SchemaTypeCast.FromAtomic(new UserAtomicCast(id, view!, table), table);
            return id;
        }

        if (!table.IsTarget(id))
        {
            var written = name.Prefix is null ? name.LocalName : $"{name.Prefix}:{name.LocalName}";
            var diagnostic = XPathDiagnostic.Create(
                XPathErrorCodes.XPST0051,
                name.Location.Offset,
                name.Location.Length
            );
            throw new XPathException(
                new XPathDiagnostic(
                    diagnostic.QName,
                    diagnostic.Kind,
                    $"The built-in type '{written}' is not supported yet as the target of a cast.",
                    diagnostic.Offset,
                    diagnostic.Length
                )
            );
        }

        return id;
    }
}
