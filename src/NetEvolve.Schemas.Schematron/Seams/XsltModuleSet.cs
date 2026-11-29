namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;

/// <summary>
/// The declarations of a principal module and of every module it includes or imports, in the order of the walk (an include is spliced
/// at its position, an import is placed before the level that imports it), each with its import precedence. The module set is the
/// output of <c>XsltModuleLinker</c> and the input of <c>XsltModuleCompiler</c>.
/// </summary>
internal sealed class XsltModuleSet
{
    internal XsltModuleSet(IReadOnlyList<XsltModuleDeclaration> declarations, XsltStaticValues? statics = null)
    {
        ArgumentNullException.ThrowIfNull(declarations);

        Declarations = declarations;
        Statics = statics;
    }

    /// <summary>Gets the set without a declaration.</summary>
    internal static XsltModuleSet Empty { get; } = new([]);

    /// <summary>Gets the declarations in the order of the walk.</summary>
    internal IReadOnlyList<XsltModuleDeclaration> Declarations { get; }

    /// <summary>Gets the static parameters and variables that the <c>use-when</c> conditions read (#1524), or <see langword="null"/> for none.</summary>
    internal XsltStaticValues? Statics { get; }
}
