namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The prolog settings that direct constructors read, kept per static context. The prolog setter <c>declare boundary-space</c> calls
/// <see cref="SetBoundarySpace"/> on the context it builds; a context derived inside a constructor takes the setting over with <see cref="Inherit"/>.
/// </summary>
internal static class DirectConstructorSettings
{
    private static readonly ConditionalWeakTable<XPathStaticContext, StrongBox<BoundarySpaceMode>> Modes = new();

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

    /// <summary>Copies the settings of a context to one that was derived from it.</summary>
    /// <param name="source">The context the other one was derived from.</param>
    /// <param name="derived">The derived context.</param>
    public static void Inherit(XPathStaticContext source, XPathStaticContext derived) =>
        SetBoundarySpace(derived, GetBoundarySpace(source));
}
