namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Evaluation.Subordinate;
using NetEvolve.Schemas.Schematron.Loading.Inclusion;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Phases;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Globals;
using NetEvolve.Schemas.Schematron.Xslt.ImportSchema;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;
using NetEvolve.Schemas.Schematron.Xslt.ItemTypes;
using NetEvolve.Schemas.Schematron.Xslt.Modules;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.Schematron.Xslt.Streaming;
using NetEvolve.Schemas.Schematron.Xslt.Transform;

/// <summary>
/// The stage Compile (design #137 AP-26): the binding is resolved, the phase selected, the parameters checked, the variables planned,
/// and the rule contexts, tests, and messages of every active pattern compiled. Every problem of the stage is reported, in the order of
/// the steps and, within a step, in document order.
/// </summary>
/// <remarks>
/// <para>
/// A parameter of the builder that the schema does not declare is <see cref="SchematronDiagnosticCodes.ParamUnknown"/>, and a
/// schema-level <c>param</c> without a default and without a value from the caller is <see cref="SchematronDiagnosticCodes.ParamMissing"/>
/// (design #137 AP-24), both at <c>Build</c>.
/// </para>
/// <para>
/// The XSLT declarations of a schema (<c>xsl:function</c>, <c>xsl:key</c>, <c>xsl:variable</c>, <c>xsl:param</c>, and
/// <c>xsl:decimal-format</c>) arrive as the module set of stage Resolve under an XSLT binding and compile in two passes, around the
/// planner of the scopes (see <see cref="XsltDeclarations"/>); the tables are kept in <see cref="CompiledProgram"/>. An element that the
/// registry does not know, such as <c>xsl:template</c>, is <see cref="SchematronDiagnosticCodes.XsltUnsupported"/> at the module that
/// holds it, and an element of another namespace is a data element and is ignored.
/// </para>
/// <para>
/// Limitations: the keys and the stylesheet functions are callable from the XPath of a rule (the keys through the key host slot that a run assigns, #776); the stylesheet functions use the binding that <see cref="XsltDeclarations.WithSignatures"/> derives before any body compiles; without a module set (the four-argument form) the XSLT children of the schema are
/// <see cref="SchematronDiagnosticCodes.XsltUnsupported"/>.
/// </para>
/// </remarks>
internal sealed class SchematronSchemaCompiler : ISchemaCompiler
{
    private const string XsltNamespace = "http://www.w3.org/1999/XSL/Transform";

    private readonly QueryBindingRegistry _bindings;

    internal SchematronSchemaCompiler(QueryBindingRegistry bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);

        _bindings = bindings;
    }

    public bool TryCompile(
        SchematronSchema effective,
        BuildSettings settings,
        IProblemSink problems,
        out CompiledSchema compiled
    ) => TryCompile(effective, settings, XsltModuleSet.Empty, problems, out compiled);

    public bool TryCompile(
        SchematronSchema effective,
        BuildSettings settings,
        XsltModuleSet modules,
        IProblemSink problems,
        out CompiledSchema compiled
    )
    {
        ArgumentNullException.ThrowIfNull(effective);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(problems);

        compiled = null!;
        if (!_bindings.TryResolve(effective, out var resolved, out var unsupported))
        {
            problems.Add(in unsupported);
            return false;
        }

        // The host functions of the caller (#1371) join the binding before the stylesheet functions derive from it.
        if (settings.HostFunctions.Count > 0 && resolved is IFunctionHostBinding hostBinding)
        {
            resolved = hostBinding.WithFunctions(HostFunctionRegistration.Resolve(settings.HostFunctions, effective));
        }

        // Declarations that the resolver linked are compiled (a set whose references were all excluded by use-when is still linked); without a module set the XSLT children of the schema are not supported.
        // The per-schema derivation (stylesheet function signatures) wraps the resolved binding first, so the recorder stays the outer layer.
        var linked = resolved.AllowsXsltInstructions && !ReferenceEquals(modules, XsltModuleSet.Empty);
        var conditions = true;
        if (linked)
        {
            // A declaration with a false use-when never compiles and never reaches a table (XSLT 2.0 section 3.12, #40).
            conditions = XsltDeclarations.TryFilter(effective, modules, resolved, settings, problems, out modules);
        }

        // Every schema-role must name the role of an xsl:import-schema of its package (XTSE4045, #2907).
        if (linked && conditions && string.Equals(resolved.Name, "xslt4", StringComparison.Ordinal))
        {
            conditions = XsltSchemaRoles.Check(modules, problems);
        }

        // The schemas of xsl:import-schema (#23) are imported before any expression compiles, so their types are in every static context.
        if (linked && conditions && settings.SchemaImporter is not null)
        {
            var roles = string.Equals(resolved.Name, "xslt4", StringComparison.Ordinal);
            conditions = XsltSchemaImports.TryImport(modules, settings, problems, roles, out var imported);
            if (imported?.Default is { } unnamed && resolved is IFunctionHostBinding schemaBinding)
            {
                resolved = schemaBinding.WithSchemaProvider(unnamed);
            }

            if (imported?.Roles is { Count: > 0 } named && resolved is IFunctionHostBinding roleBinding)
            {
                resolved = roleBinding.WithSchemaRoles(named);
            }
        }

        // The named item types of xsl:item-type (#2887) are in every static context, as the imported schema types are.
        if (linked && conditions && string.Equals(resolved.Name, "xslt4", StringComparison.Ordinal))
        {
            conditions = XsltItemTypeTable.TryBuild(modules, problems, out var namedTypes);
            if (namedTypes is not null && resolved is IFunctionHostBinding typeBinding)
            {
                resolved = typeBinding.WithNamedItemTypes(namedTypes);
            }
        }

        // The registry of this build adds xsl:evaluate (#22), as the disabled error or the run-time compile, and the host extensions (#1712).
        var dynamicSettings = settings.CompileOptions.AllowDynamicEvaluation
            ? new DynamicEvaluationSettings(settings.CompileOptions)
            : null;
        IXsltInstructionRegistry extensions = new XsltEvaluateRegistry(
            settings.Extensions.Count > 0
                ? new XsltExtensionRegistry(XsltRegistryCatalog.Shared.Default, settings.Extensions)
                : XsltRegistryCatalog.Shared.Default,
            settings.CompileOptions,
            dynamicSettings
        );
        if (settings.SchemaImporter is not null)
        {
            extensions = new XsltImportSchemaRegistry(extensions);
        }

        if (settings.ResultDocumentWriter is not null)
        {
            extensions = Xslt.Instructions.ResultDocument.Registration.Wrap(extensions);
        }

        XsltStreamingRegistry? streaming = null;
        if (settings.CompileOptions.Streaming != SchematronStreamingMode.Off)
        {
            var strict = settings.CompileOptions.Streaming == SchematronStreamingMode.Strict;
            extensions = streaming = new XsltStreamingRegistry(extensions, strict);
        }

        var binding = new CompilingBinding(
            linked ? XsltDeclarations.WithSignatures(resolved, effective, modules) : resolved
        );
        if (linked && modules.Packages is not null)
        {
            modules.OwnerBindings = XsltDeclarations.OwnerBindings(resolved, effective, modules, binding.Derive);
        }

        ScopePlan plan;
        var ok = conditions && (linked || CheckDeclarations(effective, binding, problems));
        if (!linked)
        {
            ok &= CheckParameters(effective, settings, null, problems);
        }

        ok &= PhaseSelector.TryResolve(effective, settings.Phase, problems, out var selection);
        ok &= SubordinateConstructs.TryCheck(selection.Patterns, settings.Resolver, problems);
        XsltModuleTables? tables = null;
        if (linked)
        {
            ok &= XsltDeclarations.TryCompileGlobals(
                effective,
                modules,
                binding,
                problems,
                out var globals,
                extensions
            );
            ok &= CheckParameters(effective, settings, globals.Globals, problems);
            ok &= ScopePlanner.TryPlan(
                effective,
                selection,
                globals.Globals.Declarations,
                binding,
                problems,
                out var plannedGlobals,
                settings.GlobalPatternLets
            );
            plan = plannedGlobals;
            ok &= XsltDeclarations.TryCompileFunctions(
                effective,
                modules,
                binding,
                plan,
                globals,
                problems,
                out var withFunctions,
                extensions
            );
            ok &= XsltDeclarations.TryCompileGlobalContents(
                effective,
                modules,
                binding,
                plan,
                withFunctions,
                problems,
                out var withContents,
                extensions
            );
            tables = withContents;
        }
        else
        {
            ok &= ScopePlanner.TryPlan(effective, selection, binding, problems, out plan, settings.GlobalPatternLets);
        }

        // The stx binding compiles the contexts with its own parser; its instance is streamed, so a phase condition cannot run (#69).
        IPatternMatcher matcher = new PatternMatcher(binding);
        if (resolved is StxQueryBinding && (plan.PhaseFrom is not null || plan.PhaseWhen is not null))
        {
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.ExpressionInvalid,
                    "The phase condition (from or when) is not streamable: the stx binding does not read the instance into a tree.",
                    effective.Location
                )
            );
            ok = false;
        }

        // The XSLT content of a property compiles in the scope of the rule that refers to it, also when the schema declares no module (#855).
        var contents = resolved.AllowsXsltInstructions
            ? new XsltPropertyContentCompiler(
                effective,
                binding,
                linked ? modules : null,
                tables is null ? plan.SlotCount : XsltDeclarations.PropertySlotBase(plan, tables),
                extensions
            )
            : null;
        var sets = new List<CompiledRuleSet>(plan.Patterns.Count);
        foreach (var scope in plan.Patterns)
        {
            // The pattern matcher is a seam with one implementation, so the contexts are recorded here.
            foreach (var rule in scope.Rules)
            {
                binding.Record((rule.Rule.Context ?? string.Empty), rule.Scope);
            }

            var compiledSet = RuleSetCompiler.TryCompile(
                effective,
                scope,
                matcher,
                binding,
                problems,
                out var set,
                contents
            );
            ok &= compiledSet;
            if (compiledSet)
            {
                sets.Add(set);
            }
        }

        if (streaming is not null && tables is not null)
        {
            ok &= streaming.CheckModes(tables.Templates, problems);
        }

        ResultDocumentSettings? resultDocuments = null;
        if (ok && settings.ResultDocumentWriter is { } writer && resolved.AllowsXsltInstructions)
        {
            ok = XsltOutputDefinitions.TryRead(
                linked ? modules.Declarations : [],
                problems,
                new ModuleLoader(settings.Resolver, settings.Limits),
                settings.CancellationToken,
                out var definitions
            );
            resultDocuments = ok
                ? new ResultDocumentSettings(
                    writer,
                    settings.ResultDocumentLimits,
                    definitions,
                    XsltStylesheetRunner.ProfileOf(resolved)
                )
                : null;
        }

        if (!ok)
        {
            return false;
        }

        compiled = new CompiledProgram(
            effective,
            selection.EffectivePhase,
            RuleSetCompiler.TitleText(effective.Title),
            binding,
            matcher,
            new QueryResources(settings.Resolver, settings.Limits),
            plan,
            sets,
            tables,
            settings.XsltAssertions,
            new DynamicFunctionHost(
                dynamicSettings,
                binding,
                new QueryStaticScope(effective.Namespaces, [], null, effective.Edition)
            ),
            resultDocuments
        );
        return true;
    }

    private static bool CheckDeclarations(SchematronSchema schema, CompilingBinding binding, IProblemSink problems)
    {
        var ok = true;
        if (!binding.AllowsXsltInstructions)
        {
            return ok;
        }

        foreach (var element in schema.ForeignElements)
        {
            if (string.Equals(element.NamespaceUri, XsltNamespace, StringComparison.Ordinal))
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.XsltUnsupported,
                        $"The XSLT declaration 'xsl:{element.LocalName}' is not supported: the XSLT modules of a schema are not linked and compiled yet.",
                        element.Location
                    )
                );
                ok = false;
            }
        }

        return ok;
    }

    private static bool CheckParameters(
        SchematronSchema schema,
        BuildSettings settings,
        XsltGlobalTable? globals,
        IProblemSink problems
    )
    {
        var ok = true;

        // The order of the parameters of the builder is unspecified; the issues of two builds have to be identical.
        var names = new List<string>(settings.Parameters.Keys);
        names.Sort(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (!Declares(schema, globals, name))
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.ParamUnknown,
                        $"The schema declares no parameter '{name}'.",
                        schema.Location
                    )
                );
                ok = false;
            }
        }

        // XTSE3013: a value of the host and an xsl:with-param of an xsl:use-package for one parameter (#2900).
        foreach (var global in globals?.Declarations ?? [])
        {
            if (global.IsSupplied && settings.Parameters.ContainsKey(global.ParameterName))
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.ParamUnknown,
                        $"XTSE3013: the parameter '{global.ParameterName}' is already bound by WithParameter, and an xsl:with-param of an xsl:use-package supplies a value for it too.",
                        global.Location
                    )
                );
                ok = false;
            }
        }

        foreach (var parameter in schema.Parameters)
        {
            if (parameter.Value is null && !settings.Parameters.ContainsKey(parameter.Name))
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.ParamMissing,
                        $"The parameter '{parameter.Name}' has neither a default value nor a value from the caller.",
                        parameter.Location
                    )
                );
                ok = false;
            }
        }

        return ok;
    }

    private static bool Declares(SchematronSchema schema, XsltGlobalTable? globals, string name)
    {
        // A global xsl:param takes a caller value too (#795).
        foreach (var global in globals?.Declarations ?? [])
        {
            if (global.IsParameter && string.Equals(global.ParameterName, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var parameter in schema.Parameters)
        {
            if (string.Equals(parameter.Name, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
