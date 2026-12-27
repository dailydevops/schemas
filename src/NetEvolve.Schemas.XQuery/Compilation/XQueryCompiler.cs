namespace NetEvolve.Schemas.XQuery.Compilation;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The compile entry for a main module (XQuery 1.0, section 2.2, the static analysis phase): it parses the module and compiles its body
/// through the XPath compile pipeline with the lowerings that features registered. Internal; the public API follows in its own work package.
/// </summary>
internal static class XQueryCompiler
{
    private static readonly object Gate = new();
    private static LoweringRegistry? s_registry;
    private static int s_registryVersion = -1;

    /// <summary>Compiles a main module without throwing for a static error.</summary>
    /// <param name="query">The query text.</param>
    /// <param name="context">The static context of the body, <see langword="null"/> for <see cref="XPathStaticContext.Default"/>.</param>
    /// <param name="resolver">The resolver of <c>import module</c>; <see langword="null"/> denies every import.</param>
    /// <param name="options">The limits of the module graph, <see langword="null"/> for the defaults.</param>
    /// <returns>The program, or the diagnostic.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is <see langword="null"/>.</exception>
    public static XQueryProgramCompileResult TryCompile(
        string query,
        XPathStaticContext? context = null,
        IXQueryModuleResolver? resolver = null,
        XQueryModuleOptions? options = null
    )
    {
        ArgumentNullException.ThrowIfNull(query);

        context ??= XPathStaticContext.Default;
        if (!XQueryParser.TryParse(query, out var module, out var diagnostic, context.MaxRecursionDepth, context))
        {
            return new XQueryProgramCompileResult(null, diagnostic);
        }

        var registry = Registry();
        GlobalVariables globals;
        UserFunctions? hostScope;
        try
        {
            if (module!.Imports.Count > 0)
            {
                var linked = ModuleLinker.Link(
                    module,
                    query,
                    context,
                    registry,
                    resolver,
                    options ?? XQueryModuleOptions.Default
                );
                globals = linked.Globals;
                hostScope = linked.HostScope;
            }
            else
            {
                globals = GlobalVariables.Compile(module.Variables, query, module.StaticContext, registry);
                module.Functions?.CompileBodies(module.Variables, query, module.StaticContext, registry);
                hostScope = module.Functions;
            }
        }
        catch (XPathException exception)
        {
            return new XQueryProgramCompileResult(null, exception.Diagnostic);
        }

        var compiled = HostCompilation.TryCompile(module.Body, query, globals.BodyContext, registry);
        return compiled.Success
            ? new XQueryProgramCompileResult(
                new XQueryProgram(module, query, compiled.Expression!, globals, hostScope),
                default
            )
            : new XQueryProgramCompileResult(null, compiled.Diagnostic);
    }

    /// <summary>Compiles a main module.</summary>
    /// <param name="query">The query text.</param>
    /// <param name="context">The static context of the body, <see langword="null"/> for <see cref="XPathStaticContext.Default"/>.</param>
    /// <returns>The program.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">The query does not compile.</exception>
    public static XQueryProgram Compile(string query, XPathStaticContext? context = null)
    {
        var result = TryCompile(query, context);
        return result.Success ? result.Program! : throw new XPathException(result.Diagnostic);
    }

    // The XPath lowerings plus the registered ones; rebuilt when a registration was staged after the last build.
    private static LoweringRegistry Registry()
    {
        lock (Gate)
        {
            // The version first: a registration staged between the two reads then leaves a cache that the next compile rebuilds.
            var version = XQueryExtensions.Lowerings.Version;
            var items = XQueryExtensions.Lowerings.Items;
            if (s_registry is null || s_registryVersion != version)
            {
                var registry = XPathEngine.CreateRegistry(XPathEngine.AllSlots);
                foreach (var register in items)
                {
                    register(registry);
                }

                s_registry = registry;
                s_registryVersion = version;
            }

            return s_registry;
        }
    }
}
