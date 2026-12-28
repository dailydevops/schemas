namespace NetEvolve.Schemas.XQuery.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Variables;

/// <summary>The result of linking a main module with its library modules.</summary>
internal sealed class LinkedModules
{
    /// <summary>Initializes a new instance of the <see cref="LinkedModules"/> class.</summary>
    /// <param name="globals">The global variables of every module in slot order, the main module first.</param>
    /// <param name="bodyContext">The static context of the body of the main module.</param>
    /// <param name="hostScope">The functions of a module that declares some, which enter the variables of the host; <see langword="null"/> when no module declares a function.</param>
    /// <param name="main">The module that imports the others: the main module, or the synthetic importer of a dynamic load.</param>
    /// <param name="libraryCount">The number of library modules that the graph loaded.</param>
    public LinkedModules(
        GlobalVariables globals,
        XPathStaticContext bodyContext,
        UserFunctions? hostScope,
        ModuleUnit? main = null,
        int libraryCount = 0
    )
    {
        Globals = globals;
        BodyContext = bodyContext;
        HostScope = hostScope;
        Roots = main is null ? [] : main.Imported;
        LibraryCount = libraryCount;
    }

    /// <summary>Gets the number of library modules that the graph loaded.</summary>
    public int LibraryCount { get; }

    /// <summary>Gets the library modules that the main module imports directly, in the order of its imports.</summary>
    public IReadOnlyList<ModuleUnit> Roots { get; }

    /// <summary>Gets the global variables of every module in slot order, the main module first.</summary>
    public GlobalVariables Globals { get; }

    /// <summary>Gets the static context of the body of the main module.</summary>
    public XPathStaticContext BodyContext { get; }

    /// <summary>Gets the functions that enter the variables of the host, <see langword="null"/> when no module declares a function.</summary>
    public UserFunctions? HostScope { get; }
}
