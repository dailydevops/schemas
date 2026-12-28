namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// What each owner of declarations sees besides its own declarations (DEF-13, SCH-58). The owner of a declaration of the principal
/// module and of the modules it includes or imports is the empty string; the owner of the declarations of a used package is the
/// system identifier of the package document, or, for the instance of a use with <c>xsl:override</c> or <c>xsl:with-param</c>, that system identifier with a use number (#2597). The view of an owner lists the components of used packages that the owner accepted with
/// a visibility other than hidden; a component that is not in the view of an owner cannot be reached from the declarations of that
/// owner. The view is the output of the linker; the binding and the template signatures of each owner are derived from it.
/// </summary>
internal sealed class XsltPackageViews
{
    /// <summary>The owner of the declarations of the principal module.</summary>
    internal const string Principal = "";

    private const string OriginalMarker = "\u0001original";

    private readonly Dictionary<string, List<XsltVisibleComponent>> _views;
    private readonly Dictionary<string, Dictionary<string, string>> _globals;

    internal XsltPackageViews(
        Dictionary<string, List<XsltVisibleComponent>> views,
        Dictionary<string, Dictionary<string, string>>? globals = null
    )
    {
        ArgumentNullException.ThrowIfNull(views);

        _views = views;
        _globals = globals ?? [];
    }

    /// <summary>
    /// Gets the key under which the planner holds a global variable of an owner (#2344): the plain key for the principal module and a key
    /// in a namespace of its own for a package, so the globals of two packages, and of a package and the principal module, never meet.
    /// </summary>
    /// <param name="owner">The owner that declared the global.</param>
    /// <param name="name">The expanded name of the global.</param>
    /// <returns>The planner key.</returns>
    internal static string GlobalKey(string owner, XPathQName name) =>
        VariableKey.Of(
            owner.Length == 0 ? name.NamespaceName : "\u0001" + owner + "\u0001" + name.NamespaceName,
            name.LocalName
        );

    /// <summary>
    /// Gets the globals that an owner reads by name: the planner key of each global it declares or accepted, and the key the owner writes for
    /// it. A global of another owner that is not in the map is hidden from the owner.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The map, or <see langword="null"/> when the owner has no global of a package in its view.</returns>
    internal IReadOnlyDictionary<string, string>? GlobalNamesOf(string owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        // The originals of a package read the globals of the package.
        if (IsOriginal(owner))
        {
            owner = owner.Substring(0, owner.Length - OriginalMarker.Length);
        }

        return _globals.TryGetValue(owner, out var names) ? names : null;
    }

    /// <summary>Gets the owner that holds the overridden originals of a package, which <c>xsl:original</c> reaches (#2344).</summary>
    /// <param name="owner">The owner of the package.</param>
    /// <returns>The owner of the originals.</returns>
    internal static string OriginalOf(string owner) => owner + OriginalMarker;

    /// <summary>Gets the package of an owner: the owner itself, or the package whose originals the owner holds.</summary>
    /// <param name="owner">The owner.</param>
    /// <returns>The owner of the package.</returns>
    internal static string PackageOf(string owner) =>
        IsOriginal(owner) ? owner.Substring(0, owner.Length - OriginalMarker.Length) : owner;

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
