namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using System.Collections.Generic;

/// <summary>
/// What each owner of declarations sees besides its own declarations (DEF-13, SCH-58). The owner of a declaration of the principal
/// module and of the modules it includes or imports is the empty string; the owner of the declarations of a used package is the
/// system identifier of the package document. The view of an owner lists the components of used packages that the owner accepted with
/// a visibility other than hidden; a component that is not in the view of an owner cannot be reached from the declarations of that
/// owner. The view is the output of the linker; the binding and the template signatures of each owner are derived from it.
/// </summary>
internal sealed class XsltPackageViews
{
    /// <summary>The owner of the declarations of the principal module.</summary>
    internal const string Principal = "";

    private const string OriginalMarker = "\u0001original";

    private readonly Dictionary<string, List<XsltVisibleComponent>> _views;

    internal XsltPackageViews(Dictionary<string, List<XsltVisibleComponent>> views)
    {
        ArgumentNullException.ThrowIfNull(views);

        _views = views;
    }

    /// <summary>Gets the owner that holds the overridden originals of a package, which <c>xsl:original</c> reaches (#2344).</summary>
    /// <param name="owner">The owner of the package.</param>
    /// <returns>The owner of the originals.</returns>
    internal static string OriginalOf(string owner) => owner + OriginalMarker;

    /// <summary>Gets a value indicating whether an owner holds overridden originals; they are reached by <c>xsl:original</c> only, never by name.</summary>
    /// <param name="owner">The owner.</param>
    /// <returns><see langword="true"/> for an owner made by <see cref="OriginalOf"/>.</returns>
    internal static bool IsOriginal(string owner) => owner.EndsWith(OriginalMarker, StringComparison.Ordinal);

    /// <summary>Gets the owners that have a view, which are the owners that use a package.</summary>
    internal IEnumerable<string> Owners => _views.Keys;

    /// <summary>Gets the components that an owner accepted from the packages it uses.</summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The accepted components; empty when the owner uses no package.</returns>
    internal IReadOnlyList<XsltVisibleComponent> ViewOf(string owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        return _views.TryGetValue(owner, out var view) ? view : [];
    }
}
