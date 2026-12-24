namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The declarations of a principal module and of every module it includes or imports, in the order of the walk (an include is spliced
/// at its position, an import is placed before the level that imports it), each with its import precedence. The module set is the
/// output of <c>XsltModuleLinker</c> and the input of <c>XsltModuleCompiler</c>.
/// </summary>
internal sealed class XsltModuleSet
{
    internal XsltModuleSet(
        IReadOnlyList<XsltModuleDeclaration> declarations,
        XsltStaticValues? statics = null,
        XsltPackageViews? packages = null
    )
    {
        ArgumentNullException.ThrowIfNull(declarations);

        Declarations = declarations;
        Statics = statics;
        Packages = packages;
    }

    /// <summary>Gets the set without a declaration.</summary>
    internal static XsltModuleSet Empty { get; } = new([]);

    /// <summary>Gets the declarations in the order of the walk.</summary>
    internal IReadOnlyList<XsltModuleDeclaration> Declarations { get; }

    /// <summary>Gets what each owner sees of the used packages (DEF-13), or <see langword="null"/> when no package is used.</summary>
    internal XsltPackageViews? Packages { get; }

    /// <summary>
    /// Gets or sets the bindings of the owners of the packages, which the compile of a declaration of such an owner uses instead of the
    /// binding of the schema; <see langword="null"/> when no package is used.
    /// </summary>
    internal IReadOnlyDictionary<string, IQueryBinding>? OwnerBindings { get; set; }

    /// <summary>Gets the <c>xsl:field</c> children of <c>xsl:record-type</c> declarations whose <c>use-when</c> is false (#2886); they are not part of their record type.</summary>
    internal HashSet<XPathNode> ExcludedFields { get; } = [];

    /// <summary>Gets the static parameters and variables that the <c>use-when</c> conditions read (#1524), or <see langword="null"/> for none.</summary>
    internal XsltStaticValues? Statics { get; }
}
