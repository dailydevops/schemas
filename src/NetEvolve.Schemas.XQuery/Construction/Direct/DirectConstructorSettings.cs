namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System;
using NetEvolve.Schemas.XPath.Context;

/// <summary>The prolog settings that direct constructors read, kept per static context.</summary>
internal static class DirectConstructorSettings
{
    /// <summary>Sets the boundary-space policy of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <param name="mode">The policy.</param>
    public static void SetBoundarySpace(XPathStaticContext context, BoundarySpaceMode mode) =>
        throw new NotImplementedException();

    /// <summary>Gets the boundary-space policy of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <returns>The policy, <see cref="BoundarySpaceMode.Strip"/> when none was set.</returns>
    public static BoundarySpaceMode GetBoundarySpace(XPathStaticContext context) => throw new NotImplementedException();
}
