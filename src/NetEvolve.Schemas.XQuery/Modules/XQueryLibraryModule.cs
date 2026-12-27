namespace NetEvolve.Schemas.XQuery.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Setters;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>A library module (XQuery 1.0, section 4.2): a module declaration and a prolog, and no query body.</summary>
internal sealed class XQueryLibraryModule
{
    /// <summary>Initializes a new instance of the <see cref="XQueryLibraryModule"/> class.</summary>
    /// <param name="source">The module text.</param>
    /// <param name="location">The identity of the module as the resolver named it.</param>
    /// <param name="versionDeclaration">The version declaration, <see langword="null"/> when the module has none.</param>
    /// <param name="prefix">The prefix of the module declaration.</param>
    /// <param name="targetNamespace">The target namespace of the module declaration.</param>
    /// <param name="prolog">The declarations of the prolog in source order, the binding of the module prefix first.</param>
    /// <param name="staticContext">The static context of the module: the context of the caller with the prolog applied.</param>
    /// <param name="settings">The static context components of the prolog that the engine keeps itself.</param>
    /// <param name="variables">The global variables with their expanded names, in declaration order.</param>
    /// <param name="functions">The functions with their expanded names, <see langword="null"/> when the module declares none.</param>
    public XQueryLibraryModule(
        string source,
        string location,
        VersionDeclaration? versionDeclaration,
        string prefix,
        string targetNamespace,
        IReadOnlyList<PrologDeclaration> prolog,
        XPathStaticContext staticContext,
        PrologSettings settings,
        IReadOnlyList<GlobalVariable> variables,
        UserFunctions? functions
    )
    {
        Source = source;
        Location = location;
        VersionDeclaration = versionDeclaration;
        Prefix = prefix;
        TargetNamespace = targetNamespace;
        Prolog = prolog;
        StaticContext = staticContext;
        Settings = settings;
        Variables = variables;
        Functions = functions;
        Imports = ModuleImports.Of(prolog);
    }

    /// <summary>Gets the module text.</summary>
    public string Source { get; }

    /// <summary>Gets the identity of the module as the resolver named it.</summary>
    public string Location { get; }

    /// <summary>Gets the version declaration, <see langword="null"/> when the module has none.</summary>
    public VersionDeclaration? VersionDeclaration { get; }

    /// <summary>Gets the prefix of the module declaration.</summary>
    public string Prefix { get; }

    /// <summary>Gets the target namespace of the module declaration.</summary>
    public string TargetNamespace { get; }

    /// <summary>Gets the declarations of the prolog in source order.</summary>
    public IReadOnlyList<PrologDeclaration> Prolog { get; }

    /// <summary>Gets the static context of the module, without the function resolver that links it to the modules it imports.</summary>
    public XPathStaticContext StaticContext { get; }

    /// <summary>Gets the components of the static context that the XPath context has no place for.</summary>
    public PrologSettings Settings { get; }

    /// <summary>Gets the global variables of the module in declaration order.</summary>
    public IReadOnlyList<GlobalVariable> Variables { get; }

    /// <summary>Gets the functions of the module, <see langword="null"/> when it declares none.</summary>
    public UserFunctions? Functions { get; }

    /// <summary>Gets the module imports of the prolog in source order.</summary>
    public IReadOnlyList<ModuleImportDeclaration> Imports { get; }
}
