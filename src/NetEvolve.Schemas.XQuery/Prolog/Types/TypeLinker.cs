namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using System.Collections.Generic;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Functions;

/// <summary>
/// Completes the type tables of the modules of a program once their imports are loaded: each module that imports another gets the public names of the modules it
/// imports directly, the checks that need them run, and the functions of the module are declared again, because their signatures could not bind a name of
/// an imported module while the module was parsed.
/// </summary>
internal static class TypeLinker
{
    /// <summary>Completes the tables.</summary>
    /// <param name="units">The modules of the program, each once, with their direct imports set.</param>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">A declaration is not valid (XQST0140, XQST0146, XPST0051).</exception>
    public static void Link(IReadOnlyList<ModuleUnit> units)
    {
        foreach (var unit in units)
        {
            if (DeclaredTypes.Of(unit.Context) is { HasImports: true } table)
            {
                var imported = new List<DeclaredTypes>(unit.Imported.Count);
                foreach (var other in unit.Imported)
                {
                    if (DeclaredTypes.Of(other.Context) is { } otherTable)
                    {
                        imported.Add(otherTable);
                    }
                }

                table.Link(imported);
            }
        }

        foreach (var unit in units)
        {
            if (DeclaredTypes.Of(unit.Context) is { HasImports: true } table)
            {
                table.Check();
            }
        }

        foreach (var unit in units)
        {
            if (DeclaredTypes.Of(unit.Context) is { HasImports: true } && unit.Prolog is { } prolog)
            {
                unit.Functions = UserFunctions.Redeclare(unit.Functions, prolog, unit.Context, unit.TargetNamespace);
            }
        }
    }
}
