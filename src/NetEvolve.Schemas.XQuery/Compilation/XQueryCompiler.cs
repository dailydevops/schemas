namespace NetEvolve.Schemas.XQuery.Compilation;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Types;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;
using XQueryVersion = NetEvolve.Schemas.XQuery.Api.XQueryVersion;

/// <summary>
/// The compile entry for a main module (XQuery 1.0, section 2.2, the static analysis phase): it parses the module and compiles its body
/// through the XPath compile pipeline with the lowerings that features registered. Internal; the public API follows in its own work package.
/// </summary>
internal static class XQueryCompiler
{
    private static readonly object Gate = new();
    private static readonly LoweringRegistry?[] Registries = new LoweringRegistry?[4];
    private static readonly int[] RegistryVersions = new int[4];

    /// <summary>Compiles a main module without throwing for a static error.</summary>
    /// <param name="query">The query text.</param>
    /// <param name="context">The static context of the body, <see langword="null"/> for <see cref="XPathStaticContext.Default"/>.</param>
    /// <param name="resolver">The resolver of <c>import module</c>; <see langword="null"/> denies every import.</param>
    /// <param name="options">The limits of the module graph, <see langword="null"/> for the defaults.</param>
    /// <param name="version">The language level of the query and of its library modules; it replaces the XPath version of <paramref name="context"/>.</param>
    /// <param name="dynamicResolver">
    /// The resolver that <c>fn:load-xquery-module</c> may use at run time, <see langword="null"/> to deny the function; the limits are those of <paramref name="options"/>.
    /// </param>
    /// <param name="schemaResolver">The resolver of <c>import schema</c>; <see langword="null"/>, the default, keeps the declaration the static error XQST0009.</param>
    /// <returns>The program, or the diagnostic.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is <see langword="null"/>.</exception>
    public static XQueryProgramCompileResult TryCompile(
        string query,
        XPathStaticContext? context = null,
        IXQueryModuleResolver? resolver = null,
        XQueryModuleOptions? options = null,
        XQueryVersion version = XQueryVersion.V10,
        Api.IXQueryModuleResolver? dynamicResolver = null,
        Api.BoundSchemaResolver? schemaResolver = null
    )
    {
        ArgumentNullException.ThrowIfNull(query);

        context = LanguageLevel.Apply(context ?? XPathStaticContext.Default, version);
        if (
            !XQueryParser.TryParse(
                query,
                out var module,
                out var diagnostic,
                context.MaxRecursionDepth,
                context,
                schemaResolver
            )
        )
        {
            return new XQueryProgramCompileResult(null, diagnostic);
        }

        var registry = Registry(version);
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
                DeclaredTypes
                    .Of(module.StaticContext)
                    ?.CompileExpressions(module.Variables, query, module.StaticContext, registry);
                GlobalVariables.CheckCycles(module.Variables, module.StaticContext);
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
                new XQueryProgram(
                    module,
                    query,
                    compiled.Expression!,
                    globals,
                    hostScope,
                    dynamicResolver is null
                        ? null
                        : new DynamicModuleSettings(
                            dynamicResolver,
                            options ?? XQueryModuleOptions.Default,
                            context,
                            registry
                        )
                ),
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

    // The XPath lowerings plus the registered ones of the level; rebuilt when a registration was staged after the last build.
    private static LoweringRegistry Registry(XQueryVersion level)
    {
        lock (Gate)
        {
            // The version first: a registration staged between the two reads then leaves a cache that the next compile rebuilds.
            var version = XQueryExtensions.Lowerings.Version;
            var items = XQueryExtensions.Lowerings.For(level);
            var slot = (int)level;
            if (Registries[slot] is null || RegistryVersions[slot] != version)
            {
                var registry = XPathEngine.CreateRegistry(XPathEngine.AllSlots);
                foreach (var register in items)
                {
                    register(registry);
                }

                Registries[slot] = registry;
                RegistryVersions[slot] = version;
            }

            return Registries[slot]!;
        }
    }
}
