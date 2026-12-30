namespace NetEvolve.Schemas.XQuery.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Types;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>One module of a program while it is linked: the main module or a library module, its declarations, and the modules it imports directly.</summary>
internal sealed class ModuleUnit
{
    /// <summary>Initializes a new instance of the <see cref="ModuleUnit"/> class.</summary>
    /// <param name="source">The module text.</param>
    /// <param name="location">The identity of the module, <see langword="null"/> for the main module.</param>
    /// <param name="targetNamespace">The target namespace of a library module, <see langword="null"/> for the main module.</param>
    /// <param name="context">The static context of the module with its prolog applied, without the function resolver of the link.</param>
    /// <param name="imports">The imports of the module.</param>
    /// <param name="variables">The variables of the module.</param>
    /// <param name="functions">The functions of the module, <see langword="null"/> when it declares none.</param>
    /// <param name="depth">The length of the shortest chain of imports from the main module.</param>
    /// <param name="prolog">The declarations of the prolog, <see langword="null"/> for a module that is not parsed from text.</param>
    public ModuleUnit(
        string source,
        string? location,
        string? targetNamespace,
        XPathStaticContext context,
        IReadOnlyList<ModuleImportDeclaration> imports,
        IReadOnlyList<GlobalVariable> variables,
        UserFunctions? functions,
        int depth,
        IReadOnlyList<PrologDeclaration>? prolog = null
    )
    {
        Source = source;
        Location = location;
        TargetNamespace = targetNamespace;
        Context = context;
        Imports = imports;
        Variables = variables;
        Functions = functions;
        Depth = depth;
        Prolog = prolog;
    }

    /// <summary>Gets the module text.</summary>
    public string Source { get; }

    /// <summary>Gets the identity of the module, <see langword="null"/> for the main module.</summary>
    public string? Location { get; }

    /// <summary>Gets the target namespace of a library module, <see langword="null"/> for the main module.</summary>
    public string? TargetNamespace { get; }

    /// <summary>Gets the static context of the module with its prolog applied.</summary>
    public XPathStaticContext Context { get; }

    /// <summary>Gets the imports of the module.</summary>
    public IReadOnlyList<ModuleImportDeclaration> Imports { get; }

    /// <summary>Gets the variables of the module.</summary>
    public IReadOnlyList<GlobalVariable> Variables { get; }

    /// <summary>Gets the functions of the module, <see langword="null"/> when it declares none; the link declares them again once the type tables are complete.</summary>
    public UserFunctions? Functions { get; internal set; }

    /// <summary>Gets the declarations of the prolog, <see langword="null"/> for a module that is not parsed from text.</summary>
    public IReadOnlyList<PrologDeclaration>? Prolog { get; }

    /// <summary>
    /// Gets the type table of the module, <see langword="null"/> when it has none. Only a module parsed from text owns one: the root of a dynamic load stands for the
    /// caller, whose context may carry the table of another module.
    /// </summary>
    public DeclaredTypes? Types => Prolog is null ? null : DeclaredTypes.Of(Context);

    /// <summary>Gets the length of the shortest chain of imports from the main module.</summary>
    public int Depth { get; }

    /// <summary>Gets the modules that this module imports directly, in the order of its imports, without a module twice.</summary>
    public List<ModuleUnit> Imported { get; } = [];
}
