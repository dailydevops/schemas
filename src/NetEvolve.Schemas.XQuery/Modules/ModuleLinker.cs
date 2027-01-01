namespace NetEvolve.Schemas.XQuery.Modules;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Types;
using NetEvolve.Schemas.XQuery.Prolog.Types.Records;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Links a main module with the library modules it imports (XQuery 1.0, section 4.11): it loads the modules through the resolver, declares the
/// variables and functions of all of them before any body is compiled, so that modules may depend on each other, and compiles each module against its
/// own static context, which sees the declarations of the modules it imports directly and no others.
/// </summary>
internal sealed class ModuleLinker
{
    private readonly IXQueryModuleResolver? _resolver;
    private readonly XQueryModuleOptions _options;
    private readonly XPathStaticContext _host;
    private readonly Dictionary<(string Namespace, string Location), ModuleUnit> _cache = [];
    private readonly List<ModuleUnit> _libraries = [];
    private readonly bool _dynamicRoot;
    private readonly bool _untrusted;

    private ModuleLinker(
        IXQueryModuleResolver? resolver,
        XQueryModuleOptions options,
        XPathStaticContext host,
        bool dynamicRoot,
        bool untrusted = false
    )
    {
        _untrusted = untrusted;
        _resolver = resolver;
        _options = options;
        _host = host;
        _dynamicRoot = dynamicRoot;
    }

    /// <summary>Links the main module.</summary>
    /// <param name="module">The parsed main module.</param>
    /// <param name="query">The text of the main module.</param>
    /// <param name="host">The static context of the caller, which every library module starts from.</param>
    /// <param name="registry">The lowerings.</param>
    /// <param name="resolver">The resolver of the imports, <see langword="null"/> to deny every import.</param>
    /// <param name="options">The limits of the module graph.</param>
    /// <returns>The linked program.</returns>
    /// <exception cref="XPathException">A module is not valid, an import has no module, or a limit is exceeded.</exception>
    public static LinkedModules Link(
        XQueryMainModule module,
        string query,
        XPathStaticContext host,
        LoweringRegistry registry,
        IXQueryModuleResolver? resolver,
        XQueryModuleOptions options
    )
    {
        var main = new ModuleUnit(
            query,
            null,
            null,
            module.StaticContext,
            module.Imports,
            module.Variables,
            module.Functions,
            0,
            module.Prolog
        );
        return LinkUnits(main, host, registry, new ModuleLinker(resolver, options, host, dynamicRoot: false), 0);
    }

    /// <summary>
    /// Links the library modules of one <c>fn:load-xquery-module</c> call: the same graph as for an <c>import module</c> of a main module that declares nothing else,
    /// built from the import as an object, so that the namespace and the hints are never read as query text. The modules of the namespace are the roots.
    /// </summary>
    /// <param name="targetNamespace">The namespace of the modules.</param>
    /// <param name="locationHints">The location hints in the order they were given.</param>
    /// <param name="host">The static context of the modules: the context of the caller without its variables.</param>
    /// <param name="registry">The lowerings.</param>
    /// <param name="resolver">The resolver of the modules.</param>
    /// <param name="options">The limits of the graph; the module count is what is left of the evaluation.</param>
    /// <param name="baseDepth">The nesting of the loads that this one runs in, which the chain of imports adds to.</param>
    /// <param name="slotStart">The first variable slot of the graph, above the slots of every other program of the evaluation.</param>
    /// <param name="trusted"><see langword="false"/> when the modules may not import other modules (FODC0016), which is the default of XPath 4.0.</param>
    /// <returns>The linked graph; its <see cref="LinkedModules.Roots"/> are the modules of the namespace.</returns>
    /// <exception cref="XPathException">
    /// No module is found for the namespace (FOQM0002), a module is not a library module (FOQM0003), a module is not valid, or a limit is exceeded.
    /// </exception>
    public static LinkedModules LinkDynamic(
        string targetNamespace,
        IReadOnlyList<string> locationHints,
        XPathStaticContext host,
        LoweringRegistry registry,
        IXQueryModuleResolver resolver,
        XQueryModuleOptions options,
        int baseDepth,
        int slotStart,
        bool trusted = true
    )
    {
        var import = new ModuleImportDeclaration(new SourceSpan(-1, 0), null, targetNamespace, locationHints);
        var main = new ModuleUnit(string.Empty, null, null, host, [import], [], null, baseDepth);
        return LinkUnits(
            main,
            host,
            registry,
            new ModuleLinker(resolver, options, host, dynamicRoot: true, untrusted: !trusted),
            slotStart
        );
    }

    private static LinkedModules LinkUnits(
        ModuleUnit main,
        XPathStaticContext host,
        LoweringRegistry registry,
        ModuleLinker linker,
        int slotStart
    )
    {
        linker.Load(main);

        var units = new List<ModuleUnit>(linker._libraries.Count + 1) { main };
        units.AddRange(linker._libraries);
        var offset = slotStart;
        foreach (var unit in units)
        {
            foreach (var variable in unit.Variables)
            {
                variable.SlotOffset = offset;
            }

            offset += unit.Variables.Count;
        }

        TypeLinker.Link(units);
        foreach (var unit in units)
        {
            CheckCollisions(unit);
        }

        // XQuery 3.0 removed the restriction on cycles of module imports (XQST0093): a cycle of variables is the dynamic error XQDY0054 when the run reads it.
        if (host.Version == XPathVersion.V20)
        {
            CheckCycles(units);
        }

        var hostNames = UserFunctions.HostVariableNames(host);
        var parts = new List<GlobalVariables>(units.Count);
        XPathStaticContext? bodyContext = null;
        UserFunctions? hostScope = null;
        foreach (var unit in units)
        {
            var imported = ImportedVariables(unit);
            var context = Linked(unit);
            var globals = GlobalVariables.Compile(unit.Variables, unit.Source, context, registry, imported);
            unit.Functions?.CompileBodies(unit.Variables, unit.Source, context, registry, imported, hostNames);
            unit.Types?.CompileExpressions(unit.Variables, unit.Source, context, registry, imported);
            GlobalVariables.CheckCycles(unit.Variables, context);
            hostScope ??= unit.Functions;
            bodyContext ??= globals.BodyContext;
            parts.Add(globals);
        }

        return new LinkedModules(
            GlobalVariables.Combine(parts, bodyContext!),
            bodyContext!,
            hostScope,
            main,
            linker._libraries.Count
        );
    }

    // The static context of a module with the function resolver that links it to the modules it imports.
    private static XPathStaticContext Linked(ModuleUnit unit)
    {
        var sources = new List<UserFunctions>();
        foreach (var imported in unit.Imported)
        {
            if (imported.Functions is not null)
            {
                sources.Add(imported.Functions);
            }
        }

        var types = unit.Types;
        if (sources.Count == 0 && unit.Functions is null && types is null)
        {
            return unit.Context;
        }

        // The record types in scope add their constructor functions to the functions of the module.
        IXPathFunctionResolver? resolver =
            sources.Count == 0 && unit.Functions is null
                ? null
                : new ModuleFunctionResolver(unit.Functions, sources.ToArray());
        var context = unit
            .Context.ToBuilder()
            .WithFunctionResolver(RecordConstructorResolver.Wrap(types, resolver))
            .Build();
        DirectConstructorSettings.Copy(unit.Context, context);
        return context;
    }

    private static List<GlobalVariable> ImportedVariables(ModuleUnit unit)
    {
        var all = new List<GlobalVariable>();
        foreach (var imported in unit.Imported)
        {
            foreach (var variable in imported.Variables)
            {
                if (!variable.IsPrivate)
                {
                    all.Add(variable);
                }
            }
        }

        return all;
    }

    // Loads the modules breadth first, so that the depth of a module is the shortest chain of imports that reaches it.
    private void Load(ModuleUnit main)
    {
        var queue = new Queue<ModuleUnit>();
        queue.Enqueue(main);
        while (queue.Count > 0)
        {
            var importer = queue.Dequeue();
            foreach (var import in importer.Imports)
            {
                var sources = Resolve(importer, import);
                foreach (var source in sources)
                {
                    if (!_cache.TryGetValue((import.TargetNamespace, source.Location), out var unit))
                    {
                        unit = Create(importer, import, source);
                        queue.Enqueue(unit);
                    }

                    // A module that imports itself sees its own declarations already.
                    if (unit != importer && !importer.Imported.Contains(unit))
                    {
                        importer.Imported.Add(unit);
                    }
                }
            }
        }

        if (_host.Version != XPathVersion.V20)
        {
            ShareNamespaces(main);
        }
    }

    // XQuery 3.0, section 4.12: an import of a namespace makes the declarations of every loaded module of that namespace visible, also of a module that another
    // import brought in. This only links modules that are loaded already; it never asks the resolver again.
    private void ShareNamespaces(ModuleUnit main)
    {
        AddSameNamespace(main);
        foreach (var unit in _libraries)
        {
            AddSameNamespace(unit);
        }
    }

    private void AddSameNamespace(ModuleUnit importer)
    {
        foreach (var import in importer.Imports)
        {
            foreach (var library in _libraries)
            {
                if (
                    library != importer
                    && string.Equals(library.TargetNamespace, import.TargetNamespace, StringComparison.Ordinal)
                    && !importer.Imported.Contains(library)
                )
                {
                    importer.Imported.Add(library);
                }
            }
        }
    }

    // One request per location hint in the order they are written; an import without a hint asks once without one. Under XQuery 1.0 the first hint that yields
    // modules wins; from XQuery 3.0 on every hint is asked and the modules of all of them are imported (a hint that yields nothing is skipped, the import fails only
    // when no hint yields a module), so every request still passes the limits of the graph.
    private IReadOnlyList<XQueryModuleSource> Resolve(ModuleUnit importer, ModuleImportDeclaration import)
    {
        // An untrusted module reaches no external resource: only the import of the load itself (its importer has no location) is served.
        if (_untrusted && importer.Location is not null)
        {
            throw DynamicRoot(
                DynamicErrorCodes.NotTrusted,
                $"The untrusted module '{importer.Location}' imports the namespace '{import.TargetNamespace}'."
            );
        }

        if (_resolver is not null)
        {
            var baseUri = importer.Context.StaticBase.Text;
            if (import.LocationHints.Count == 0)
            {
                var found = _resolver.Resolve(new XQueryModuleRequest(import.TargetNamespace, null, baseUri));
                if (found is { Count: > 0 })
                {
                    return found;
                }
            }

            var all = _host.Version == XPathVersion.V20 ? null : new List<XQueryModuleSource>();
            foreach (var hint in import.LocationHints)
            {
                var found = _resolver.Resolve(new XQueryModuleRequest(import.TargetNamespace, hint, baseUri));
                if (found is not { Count: > 0 })
                {
                    continue;
                }

                if (all is null)
                {
                    return found;
                }

                foreach (var source in found)
                {
                    if (!Contains(all, source))
                    {
                        all.Add(source);
                    }
                }
            }

            if (all is { Count: > 0 })
            {
                return all;
            }
        }

        throw _dynamicRoot && importer.Location is null
            ? DynamicRoot(
                DynamicErrorCodes.NoModule,
                $"No module was found for the namespace '{import.TargetNamespace}'."
            )
            : NotFound(import, $"No module was found for the namespace '{import.TargetNamespace}'.");
    }

    private static bool Contains(List<XQueryModuleSource> sources, XQueryModuleSource candidate)
    {
        foreach (var source in sources)
        {
            if (string.Equals(source.Location, candidate.Location, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private ModuleUnit Create(ModuleUnit importer, ModuleImportDeclaration import, XQueryModuleSource source)
    {
        var depth = importer.Depth + 1;
        if (depth > _options.MaxImportDepth)
        {
            throw Engine(
                ModuleErrorCodes.ImportDepthExceeded,
                $"The imports are nested deeper than the limit of {_options.MaxImportDepth} (MaxImportDepth).",
                import
            );
        }

        if (_libraries.Count >= _options.MaxModuleCount)
        {
            throw Engine(
                ModuleErrorCodes.ModuleCountExceeded,
                $"The program imports more than the limit of {_options.MaxModuleCount} library modules (MaxModuleCount).",
                import
            );
        }

        if (Encoding.UTF8.GetByteCount(source.Text) > ValidationLimits.Default.MaxResourceSize)
        {
            throw Engine(
                ModuleErrorCodes.ModuleSizeExceeded,
                $"The module is larger than the limit of {ValidationLimits.Default.MaxResourceSize} bytes (MaxResourceSize).",
                import
            );
        }

        if (!XQueryParser.TryParseLibrary(source.Text, source.Location, _host, out var library, out var diagnostic))
        {
            throw diagnostic.Message.Length == 0
                ? _dynamicRoot && importer.Location is null
                    ? DynamicRoot(
                        DynamicErrorCodes.StaticError,
                        $"The module '{source.Location}' is not a library module."
                    )
                    : NotFound(import, $"The module '{source.Location}' is not a library module.")
                : new XPathException(diagnostic);
        }

        if (!string.Equals(library!.TargetNamespace, import.TargetNamespace, StringComparison.Ordinal))
        {
            throw _dynamicRoot && importer.Location is null
                ? DynamicRoot(
                    DynamicErrorCodes.NoModule,
                    $"The module '{source.Location}' is in the namespace '{library.TargetNamespace}', not in '{import.TargetNamespace}'."
                )
                : NotFound(
                    import,
                    $"The module '{source.Location}' is in the namespace '{library.TargetNamespace}', not in '{import.TargetNamespace}'."
                );
        }

        var unit = new ModuleUnit(
            library.Source,
            library.Location,
            library.TargetNamespace,
            library.StaticContext,
            library.Imports,
            library.Variables,
            library.Functions,
            depth,
            library.Prolog
        );
        _cache.Add((import.TargetNamespace, source.Location), unit);
        _libraries.Add(unit);
        return unit;
    }

    // A module may not declare what it imports, and two imported modules may not declare the same variable or function.
    private static void CheckCollisions(ModuleUnit unit)
    {
        var variables = new HashSet<XPathQName>();
        foreach (var variable in unit.Variables)
        {
            _ = variables.Add(variable.Name);
        }

        var functions = new HashSet<(XPathQName, int)>();
        if (unit.Functions is not null)
        {
            foreach (var function in unit.Functions.Functions)
            {
                _ = functions.Add((function.Name, function.MinArity));
            }
        }

        foreach (var imported in unit.Imported)
        {
            foreach (var variable in imported.Variables)
            {
                if (!variable.IsPrivate && !variables.Add(variable.Name))
                {
                    throw XQueryErrors.CreateException(
                        "XQST0049",
                        $"The variable '{variable.Declaration.Name.LocalName}' is declared twice.",
                        unit.Imports.Count > 0 ? unit.Imports[0].Location.Offset : -1,
                        unit.Imports.Count > 0 ? unit.Imports[0].Location.Length : 0
                    );
                }
            }

            if (imported.Functions is null)
            {
                continue;
            }

            foreach (var function in imported.Functions.Functions)
            {
                if (!function.IsPrivate && !functions.Add((function.Name, function.MinArity)))
                {
                    throw XQueryErrors.CreateException(
                        "XQST0034",
                        $"The function '{function.Declaration.LocalName}' with {function.MinArity} parameters is declared twice.",
                        unit.Imports.Count > 0 ? unit.Imports[0].Location.Offset : -1,
                        unit.Imports.Count > 0 ? unit.Imports[0].Location.Length : 0
                    );
                }
            }
        }
    }

    // A module depends on another when one of its variable initializers or function bodies refers to a variable or function of that module (section 4.11).
    // Modules that only import each other are no cycle; modules that depend on each other through a chain of references are XQST0093.
    private static void CheckCycles(List<ModuleUnit> units)
    {
        var edges = new Dictionary<ModuleUnit, List<ModuleUnit>>();
        foreach (var unit in units)
        {
            if (unit.Imported.Count > 0)
            {
                edges.Add(unit, Dependencies(unit));
            }
        }

        var state = new Dictionary<ModuleUnit, int>();
        foreach (var unit in units)
        {
            Visit(unit, edges, state);
        }
    }

    private static void Visit(
        ModuleUnit unit,
        Dictionary<ModuleUnit, List<ModuleUnit>> edges,
        Dictionary<ModuleUnit, int> state
    )
    {
        if (state.TryGetValue(unit, out var seen))
        {
            if (seen == 1)
            {
                throw XQueryErrors.CreateException(
                    ModuleErrorCodes.CyclicDependency,
                    $"The module '{unit.Location}' depends on itself through the modules it imports.",
                    -1,
                    0
                );
            }

            return;
        }

        state[unit] = 1;
        if (edges.TryGetValue(unit, out var targets))
        {
            foreach (var target in targets)
            {
                Visit(target, edges, state);
            }
        }

        state[unit] = 2;
    }

    private static List<ModuleUnit> Dependencies(ModuleUnit unit)
    {
        var variables = new List<VariableReference>();
        var calls = new List<FunctionCall>();
        foreach (var variable in unit.Variables)
        {
            if (variable.Declaration.Initializer is { } initializer)
            {
                Collect(initializer, variables, calls);
            }
        }

        if (unit.Functions is not null)
        {
            foreach (var function in unit.Functions.Functions)
            {
                if (function.Declaration.Body is { } body)
                {
                    Collect(body, variables, calls);
                }
            }
        }

        var targets = new List<ModuleUnit>();
        foreach (var imported in unit.Imported)
        {
            if (!ReferencesModule(unit, imported, variables, calls) || targets.Contains(imported))
            {
                continue;
            }

            targets.Add(imported);
        }

        return targets;
    }

    private static bool ReferencesModule(
        ModuleUnit unit,
        ModuleUnit imported,
        List<VariableReference> variables,
        List<FunctionCall> calls
    )
    {
        foreach (var reference in variables)
        {
            if (Expand(reference.Name, unit.Context, function: false) is not { } name)
            {
                continue;
            }

            foreach (var variable in imported.Variables)
            {
                if (!variable.IsPrivate && variable.Name == name)
                {
                    return true;
                }
            }
        }

        if (imported.Functions is null)
        {
            return false;
        }

        foreach (var call in calls)
        {
            if (
                Expand(call.Name, unit.Context, function: true) is { } name
                && imported.Functions.TryResolveImported(name, call.Arguments.Count, out _)
            )
            {
                return true;
            }
        }

        return false;
    }

    private static void Collect(SyntaxNode node, List<VariableReference> variables, List<FunctionCall> calls)
    {
        switch (node)
        {
            case VariableReference reference:
                variables.Add(reference);
                break;
            case FunctionCall call:
                calls.Add(call);
                break;
            default:
                break;
        }

        foreach (var child in node.Children)
        {
            Collect(child, variables, calls);
        }
    }

    // An unprefixed variable name is in no namespace; an unprefixed function name is in the default function namespace (section 3.1.2).
    private static XPathQName? Expand(QualifiedName name, XPathStaticContext context, bool function)
    {
        if (name.NamespaceUri is not null)
        {
            return new XPathQName(name.NamespaceUri, name.LocalName);
        }

        if (name.Prefix is null)
        {
            return new XPathQName(function ? context.DefaultFunctionNamespace : string.Empty, name.LocalName);
        }

        return context.TryResolveNamespace(name.Prefix, out var namespaceName) && namespaceName is not null
            ? new XPathQName(namespaceName, name.LocalName)
            : null;
    }

    private static XPathException NotFound(ModuleImportDeclaration import, string message) =>
        XQueryErrors.CreateException(
            ModuleErrorCodes.ModuleNotFound,
            message,
            import.Location.Offset,
            import.Location.Length
        );

    private static XPathException DynamicRoot(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));

    private static XPathException Engine(XPathErrorCode code, string message, ModuleImportDeclaration import) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Engine, message, import.Location.Offset, import.Location.Length));
}
