namespace NetEvolve.Schemas.XQuery.Syntax;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Setters;
using NetEvolve.Schemas.XQuery.Prolog.Variables;

/// <summary>A main module (XQuery 1.0, section 4.2): an optional version declaration, the prolog, and the query body.</summary>
internal sealed class XQueryMainModule
{
    /// <summary>Initializes a new instance of the <see cref="XQueryMainModule"/> class.</summary>
    /// <param name="versionDeclaration">The version declaration, <see langword="null"/> when the query has none.</param>
    /// <param name="prolog">The prolog declarations in source order.</param>
    /// <param name="body">The query body.</param>
    /// <param name="staticContext">The static context of the body: the context of the caller with the prolog applied.</param>
    /// <param name="settings">The static context components of the prolog that the engine keeps itself.</param>
    /// <param name="variables">The global variables with their expanded names, in declaration order; <see langword="null"/> for none.</param>
    /// <param name="functions">The user-defined functions with their expanded names, in declaration order; <see langword="null"/> for none.</param>
    public XQueryMainModule(
        VersionDeclaration? versionDeclaration,
        IReadOnlyList<PrologDeclaration> prolog,
        Expression body,
        XPathStaticContext staticContext,
        PrologSettings settings,
        IReadOnlyList<GlobalVariable>? variables = null,
        UserFunctions? functions = null
    )
    {
        VersionDeclaration = versionDeclaration;
        Prolog = prolog;
        Body = body;
        StaticContext = staticContext;
        Settings = settings;
        Variables = variables ?? [];
        Functions = functions;
        Imports = ModuleImports.Of(prolog);
    }

    /// <summary>Gets the version declaration, <see langword="null"/> when the query has none.</summary>
    public VersionDeclaration? VersionDeclaration { get; }

    /// <summary>Gets the prolog declarations in source order; empty until a feature registers a declaration parser.</summary>
    public IReadOnlyList<PrologDeclaration> Prolog { get; }

    /// <summary>Gets the query body, an XPath 2.0 expression that may hold nodes of registered features.</summary>
    public Expression Body { get; }

    /// <summary>Gets the static context of the body: the context of the caller with the namespace declarations, the base URI, and the default collation of the prolog applied.</summary>
    public XPathStaticContext StaticContext { get; }

    /// <summary>Gets the components of the static context that the XPath context has no place for: boundary-space, construction, ordering mode, empty order, copy-namespaces, and the options.</summary>
    public PrologSettings Settings { get; }

    /// <summary>Gets the global variables of the prolog with their expanded names, in declaration order.</summary>
    public IReadOnlyList<GlobalVariable> Variables { get; }

    /// <summary>Gets the user-defined functions of the prolog with their expanded names, in declaration order; <see langword="null"/> when the module declares none.</summary>
    public UserFunctions? Functions { get; }

    /// <summary>Gets the module imports of the prolog in source order.</summary>
    public IReadOnlyList<ModuleImportDeclaration> Imports { get; }
}
