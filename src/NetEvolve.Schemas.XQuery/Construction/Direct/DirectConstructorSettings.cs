namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Construction.Core;

/// <summary>
/// The prolog settings that direct constructors and <c>order by</c> read, kept per static context. The prolog setter <c>declare boundary-space</c> calls
/// <see cref="SetBoundarySpace"/> on the context it builds; a context derived inside a constructor takes the setting over with <see cref="Inherit"/>.
/// </summary>
internal static class DirectConstructorSettings
{
    private static readonly ConditionalWeakTable<XPathStaticContext, StrongBox<BoundarySpaceMode>> Modes = new();
    private static readonly ConditionalWeakTable<XPathStaticContext, DirectNamespaceDeclaration[]> Enclosing = new();
    private static readonly ConditionalWeakTable<XPathStaticContext, StrongBox<XQueryConstructionOptions>> CopyModes =
        new();
    private static readonly ConditionalWeakTable<XPathStaticContext, StrongBox<bool>> EmptyOrders = new();

    private static readonly ConditionalWeakTable<XPathStaticContext, StrongBox<bool>> FixedElementNamespaces = new();

    /// <summary>Sets whether the default element namespace is fixed (<c>declare fixed default element namespace</c>).</summary>
    /// <param name="context">The static context.</param>
    /// <param name="isFixed">Whether an <c>xmlns</c> attribute leaves the default unchanged.</param>
    public static void SetFixedElementNamespace(XPathStaticContext context, bool isFixed)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = FixedElementNamespaces.Remove(context);
        FixedElementNamespaces.Add(context, new StrongBox<bool>(isFixed));
    }

    /// <summary>Gets whether the default element namespace of a static context is fixed.</summary>
    /// <param name="context">The static context.</param>
    /// <returns><see langword="false"/> when none was set.</returns>
    public static bool GetFixedElementNamespace(XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return FixedElementNamespaces.TryGetValue(context, out var box) && box.Value;
    }

    /// <summary>Sets the default order of empty sequences of a static context (<c>declare default order</c>).</summary>
    /// <param name="context">The static context.</param>
    /// <param name="emptyGreatest">Whether the default is <c>empty greatest</c>.</param>
    public static void SetEmptyGreatest(XPathStaticContext context, bool emptyGreatest)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = EmptyOrders.Remove(context);
        EmptyOrders.Add(context, new StrongBox<bool>(emptyGreatest));
    }

    /// <summary>Gets whether an empty ordering key is the greatest value by default.</summary>
    /// <param name="context">The static context.</param>
    /// <returns><see langword="false"/>, which is <c>empty least</c>, when none was set.</returns>
    public static bool GetEmptyGreatest(XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return EmptyOrders.TryGetValue(context, out var box) && box.Value;
    }

    /// <summary>Sets the boundary-space policy of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <param name="mode">The policy.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static void SetBoundarySpace(XPathStaticContext context, BoundarySpaceMode mode)
    {
        ArgumentNullException.ThrowIfNull(context);

        // AddOrUpdate does not exist on every target, so the entry is replaced in two steps.
        _ = Modes.Remove(context);
        Modes.Add(context, new StrongBox<BoundarySpaceMode>(mode));
    }

    /// <summary>Gets the boundary-space policy of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <returns>The policy, <see cref="BoundarySpaceMode.Strip"/> when none was set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static BoundarySpaceMode GetBoundarySpace(XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return Modes.TryGetValue(context, out var box) ? box.Value : BoundarySpaceMode.Strip;
    }

    /// <summary>Sets the <c>copy-namespaces</c> modes of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <param name="options">The modes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static void SetCopyNamespaces(XPathStaticContext context, XQueryConstructionOptions options)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = CopyModes.Remove(context);
        CopyModes.Add(context, new StrongBox<XQueryConstructionOptions>(options));
    }

    /// <summary>Gets the <c>copy-namespaces</c> modes of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <returns>The modes, <c>preserve, inherit</c> when none were set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static XQueryConstructionOptions GetCopyNamespaces(XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return CopyModes.TryGetValue(context, out var box) ? box.Value : XQueryConstructionOptions.Default;
    }

    /// <summary>Copies the prolog settings of a context to one that was derived from it, for example to the context of a function body.</summary>
    /// <param name="source">The context the other one was derived from.</param>
    /// <param name="derived">The derived context.</param>
    public static void Copy(XPathStaticContext source, XPathStaticContext derived)
    {
        SetBoundarySpace(derived, GetBoundarySpace(source));
        SetCopyNamespaces(derived, GetCopyNamespaces(source));
        SetEmptyGreatest(derived, GetEmptyGreatest(source));
        SetFixedElementNamespace(derived, GetFixedElementNamespace(source));
    }

    /// <summary>Gets the namespace declarations of the direct constructors that enclose the code of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <returns>The declarations; none outside a direct constructor.</returns>
    public static IReadOnlyList<DirectNamespaceDeclaration> GetEnclosingDeclarations(XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return Enclosing.TryGetValue(context, out var declarations) ? declarations : [];
    }

    /// <summary>Copies the settings of a context to one that was derived from it, and adds the declarations of the constructor the derived context belongs to.</summary>
    /// <param name="source">The context the other one was derived from.</param>
    /// <param name="derived">The derived context.</param>
    /// <param name="declarations">The namespace declarations of the constructor; they replace the enclosing ones of the same prefix.</param>
    public static void Inherit(
        XPathStaticContext source,
        XPathStaticContext derived,
        IReadOnlyList<DirectNamespaceDeclaration> declarations
    )
    {
        Copy(source, derived);
        var merged = new List<DirectNamespaceDeclaration>();
        foreach (var inherited in GetEnclosingDeclarations(source))
        {
            var overridden = false;
            foreach (var declaration in declarations)
            {
                overridden |= string.Equals(declaration.Prefix, inherited.Prefix, StringComparison.Ordinal);
            }

            if (!overridden)
            {
                merged.Add(inherited);
            }
        }

        merged.AddRange(declarations);
        Enclosing.Add(derived, [.. merged]);
    }
}
