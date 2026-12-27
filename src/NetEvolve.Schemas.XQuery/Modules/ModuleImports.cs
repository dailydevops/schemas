namespace NetEvolve.Schemas.XQuery.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>Reads the module imports out of a prolog.</summary>
internal static class ModuleImports
{
    /// <summary>Collects the module imports of a prolog in source order.</summary>
    /// <param name="prolog">The declarations.</param>
    /// <returns>The imports, empty when there is none.</returns>
    public static IReadOnlyList<ModuleImportDeclaration> Of(IReadOnlyList<PrologDeclaration> prolog)
    {
        List<ModuleImportDeclaration>? imports = null;
        foreach (var declaration in prolog)
        {
            if (declaration is ModuleImportDeclaration import)
            {
                (imports ??= []).Add(import);
            }
        }

        return imports ?? (IReadOnlyList<ModuleImportDeclaration>)[];
    }
}
