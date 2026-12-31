namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.AttributeSets;
using NetEvolve.Schemas.Schematron.Xslt.Documents;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Globals;
using NetEvolve.Schemas.Schematron.Xslt.ImportSchema;
using NetEvolve.Schemas.Schematron.Xslt.ItemTypes;
using NetEvolve.Schemas.Schematron.Xslt.Modules;
using NetEvolve.Schemas.Schematron.Xslt.NamespaceAliases;
using NetEvolve.Schemas.Schematron.Xslt.RecordTypes;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The compile step of the XSLT declarations of a schema (design #150 EP-14): it owns the scope, the binding, and the compile context
/// that <see cref="XsltModuleCompiler"/> leaves to the caller. The declarations compile in two passes because a function sees the
/// slots of the global variables, which the planner assigns from the globals that won the import precedence: the first pass compiles
/// everything except <c>xsl:function</c> and <c>xsl:key</c>, the planner runs over its globals, and the second pass compiles the functions and the keys (whose match patterns may start at a global variable) in a scope
/// with the names of the plan.
/// </summary>
internal sealed class XsltDeclarations
{
    private readonly XsltOrigin _schema;
    private readonly XsltModuleSet? _modules;
    private readonly Dictionary<string, XsltTemplateSignatures> _ownerTemplates = new(StringComparer.Ordinal);
    private IQueryBinding _binding;
    private readonly IXsltInstructionRegistry _registry;
    private IReadOnlyList<string> _variableNames;
    private readonly ScopePlan? _plan;
    private readonly Dictionary<string, IReadOnlyList<string>> _ownerNames = new(StringComparer.Ordinal);
    private readonly XsltAttributeSets? _attributeSets;
    private readonly Dictionary<string, IReadOnlyList<(XPathQName Name, XPathNode Element)>> _accumulators = new(
        StringComparer.Ordinal
    );
    private readonly XsltStaticValues? _statics;

    private readonly XsltNamespaceAliasTable _aliases;
    private XsltTemplateSignatures _templates;

    private XsltDeclarations(
        XsltOrigin schema,
        IQueryBinding binding,
        IReadOnlyList<string> variableNames,
        XsltNamespaceAliasTable aliases,
        XsltModuleSet? modules = null,
        XsltStaticValues? statics = null,
        IXsltInstructionRegistry? registry = null,
        ScopePlan? plan = null
    )
    {
        _statics = statics ?? modules?.Statics;
        _modules = modules;
        _aliases = aliases;
        _schema = schema;
        _binding = binding;
        _registry = registry ?? XsltRegistryCatalog.Shared.Default;
        _variableNames = variableNames;
        _plan = plan;
        _templates = modules is null
            ? XsltTemplateSignatures.Empty
            : XsltTemplateSignatures.Create(modules, schema.Namespaces);

        // The instructions that use an attribute set compile in the second pass and later, where the names of the plan are known (#34).
        _attributeSets = modules is null
            ? null
            : new XsltAttributeSets(XsltAttributeSetTable.Create(modules), TryCompileAttribute);
    }

    /// <summary>
    /// Gives a binding the signature of every stylesheet function of the modules, before any body is compiled (design #150 EP-13): a
    /// call of a function then compiles in a rule, a variable, and another function body, and a call with an arity that no function
    /// declares stays the static error XPST0017. One signature-only host function stands for every declaration of a name and arity;
    /// the winner is resolved when the call runs. A declaration with an invalid name is left to the compile of the function, which
    /// reports it.
    /// </summary>
    /// <param name="binding">The binding of the schema.</param>
    /// <param name="schema">The effective schema, whose namespaces bind the prefix of a function name.</param>
    /// <param name="modules">The linked modules.</param>
    /// <returns>The derived binding, or <paramref name="binding"/> when it takes no host functions or the modules declare no function.</returns>
    internal static IQueryBinding WithSignatures(IQueryBinding binding, XsltOrigin schema, XsltModuleSet modules)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(modules);

        if (binding is not IFunctionHostBinding host)
        {
            return binding;
        }

        var scopes = new XsltDeclarations(schema, binding, [], XsltNamespaceAliasTable.Empty);
        var functions = new List<XPathHostFunction>();
        AddFunctions(functions, binding, schema, modules, scopes, XsltPackageViews.Principal);
        AddAccumulatorFunctions(functions, schema, modules);

        return functions.Count == 0 ? binding : host.WithFunctions(functions);
    }

    // accumulator-before and accumulator-after exist as soon as any module, of a package or not, declares an accumulator.
    private static void AddAccumulatorFunctions(
        List<XPathHostFunction> functions,
        XsltOrigin schema,
        XsltModuleSet modules
    )
    {
        foreach (var declaration in modules.Declarations)
        {
            if (XsltElementReader.IsXslt(declaration.Element.Node, "accumulator"))
            {
                functions.Add(new XsltAccumulatorFunction(after: false, schema.Namespaces));
                functions.Add(new XsltAccumulatorFunction(after: true, schema.Namespaces));
                return;
            }
        }
    }

    // The signature of every function an owner can call: the functions it declares, and those it accepted from the packages it uses.
    // A call finds its function by the owner that declared it, so a private function of a package and a function of the same name
    // elsewhere do not meet (DEF-13).
    private static void AddFunctions(
        List<XPathHostFunction> functions,
        IQueryBinding binding,
        XsltOrigin schema,
        XsltModuleSet modules,
        XsltDeclarations scopes,
        string owner
    )
    {
        var seen = new HashSet<(XPathQName Name, int Arity)>();
        foreach (var declaration in modules.Declarations)
        {
            var parameters = new List<KeywordParameter>();
            if (
                string.Equals(declaration.Owner, owner, StringComparison.Ordinal)
                && !XsltPackageViews.IsOriginal(owner)
                && XsltElementReader.IsXslt(declaration.Element.Node, "function")
                && XsltFunctionInstruction.TryReadSignature(
                    declaration.Element,
                    schema.Namespaces,
                    out var name,
                    out var arity,
                    out var minArity,
                    binding,
                    scopes.Scope(declaration.Element),
                    modules.Statics,
                    parameters
                )
            )
            {
                // One signature per positional arity of the range: a call that omits trailing optional parameters resolves to the function.
                for (var supplied = minArity; supplied <= arity; supplied++)
                {
                    if (seen.Add((name, supplied)))
                    {
                        functions.Add(new XsltUserFunction(name, supplied, owner, parameters));
                    }
                }
            }
        }

        // The constructor functions of xsl:record-type (#2886) are functions of the module, one for each number of arguments.
        foreach (var declaration in modules.Declarations)
        {
            if (
                string.Equals(declaration.Owner, owner, StringComparison.Ordinal)
                && !XsltPackageViews.IsOriginal(owner)
                && XsltElementReader.IsXslt(declaration.Element.Node, "record-type")
                && XsltItemTypeTable.Of(declaration.Element) is { } table
                && table.TryGetRecord(declaration.Element, out var record)
                && record.Declaration.HasConstructor
            )
            {
                foreach (var arity in XsltRecordConstructors.Arities(record))
                {
                    if (seen.Add((record.Declaration.Name, arity)))
                    {
                        functions.Add(
                            new XsltUserFunction(record.Declaration.Name, arity, owner, isRecordConstructor: true)
                        );
                    }
                }
            }
        }

        // xsl:original(...) of an override reaches the original of its package, which sits under the owner of the originals (#2344).
        var originals = XsltPackageViews.OriginalOf(owner);
        var arities = new HashSet<int>();
        foreach (var declaration in modules.Declarations)
        {
            if (
                string.Equals(declaration.Owner, originals, StringComparison.Ordinal)
                && XsltElementReader.IsXslt(declaration.Element.Node, "function")
                && XsltFunctionInstruction.TryReadSignature(
                    declaration.Element,
                    schema.Namespaces,
                    out _,
                    out var originalArity,
                    out var originalMin,
                    binding,
                    scopes.Scope(declaration.Element),
                    modules.Statics
                )
            )
            {
                for (var supplied = originalMin; supplied <= originalArity; supplied++)
                {
                    if (arities.Add(supplied))
                    {
                        functions.Add(new XsltOriginalFunction(supplied, originals));
                    }
                }
            }
        }

        if (modules.Packages is not { } packages)
        {
            return;
        }

        // The linker reads a function of a package by name and arity; the arity range is read again here, where the binding is known.
        var minimums =
            new Dictionary<(string Owner, XPathQName Name, int Arity), (int Min, List<KeywordParameter> Parameters)>();
        foreach (var declaration in modules.Declarations)
        {
            var declaredParameters = new List<KeywordParameter>();
            if (
                XsltElementReader.IsXslt(declaration.Element.Node, "function")
                && XsltFunctionInstruction.TryReadSignature(
                    declaration.Element,
                    schema.Namespaces,
                    out var declared,
                    out var declaredArity,
                    out var declaredMin,
                    binding,
                    scopes.Scope(declaration.Element),
                    modules.Statics,
                    declaredParameters
                )
            )
            {
                minimums[(declaration.Owner, declared, declaredArity)] = (declaredMin, declaredParameters);
            }
        }

        foreach (var component in packages.ViewOf(owner))
        {
            if (!component.IsFunction)
            {
                continue;
            }

            var min = minimums.TryGetValue((component.Owner, component.Name, component.Arity), out var found)
                ? found.Min
                : component.Arity;
            for (var supplied = min; supplied <= component.Arity; supplied++)
            {
                if (seen.Add((component.Name, supplied)))
                {
                    functions.Add(new XsltUserFunction(component.Name, supplied, component.Owner, found.Parameters));
                }
            }
        }
    }

    /// <summary>
    /// Derives the binding of every package that the modules use (DEF-13): it holds the functions the package declares and accepted,
    /// and none of the functions of the principal module, so a package cannot call what it does not see.
    /// </summary>
    /// <param name="binding">The binding of the schema before the stylesheet functions are added.</param>
    /// <param name="schema">The effective schema.</param>
    /// <param name="modules">The linked modules.</param>
    /// <param name="wrap">Wraps a derived binding the way the binding of the schema is wrapped.</param>
    /// <returns>The bindings by owner, or <see langword="null"/> when no package is used or the binding takes no host functions.</returns>
    internal static IReadOnlyDictionary<string, IQueryBinding>? OwnerBindings(
        IQueryBinding binding,
        SchematronSchema schema,
        XsltModuleSet modules,
        Func<IQueryBinding, IQueryBinding> wrap
    )
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(wrap);

        if (binding is not IFunctionHostBinding host || modules.Packages is null)
        {
            return null;
        }

        var scopes = new XsltDeclarations(schema, binding, [], XsltNamespaceAliasTable.Empty);
        var owners = new HashSet<string>(StringComparer.Ordinal);
        foreach (var declaration in modules.Declarations)
        {
            if (declaration.Owner.Length > 0)
            {
                _ = owners.Add(declaration.Owner);
            }
        }

        var result = new Dictionary<string, IQueryBinding>(StringComparer.Ordinal);
        foreach (var owner in owners)
        {
            var functions = new List<XPathHostFunction>();
            AddFunctions(functions, binding, schema, modules, scopes, owner);
            AddAccumulatorFunctions(functions, schema, modules);
            result.Add(owner, wrap(functions.Count == 0 ? binding : host.WithFunctions(functions)));
        }

        return result;
    }

    /// <summary>
    /// Removes the declarations whose <c>use-when</c> condition is false (XSLT 2.0 section 3.12, #40). The static parameters and
    /// variables (<c>static="yes"</c>, #1524) are settled on the way, in declaration order, so a later condition reads them.
    /// </summary>
    /// <param name="schema">The effective schema.</param>
    /// <param name="modules">The linked modules.</param>
    /// <param name="binding">The binding that compiles and runs the conditions.</param>
    /// <param name="settings">The settings; their parameters give the static parameters their values.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="kept">The declarations that stay.</param>
    /// <returns><see langword="false"/> when a condition or a static value did not compile or failed.</returns>
    internal static bool TryFilter(
        XsltOrigin schema,
        XsltModuleSet modules,
        IQueryBinding binding,
        BuildSettings settings,
        IProblemSink problems,
        out XsltModuleSet kept
    )
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(problems);

        var step = new XsltDeclarations(schema, binding, [], XsltNamespaceAliasTable.Empty);
        var ok = true;

        // One object for the build: the token, the work budget, and the run that the conditions and the static values share.
        var statics = new XsltStaticValues(XsltStaticValues.DefaultWorkUnits, settings.CancellationToken);
        var selected = new List<XsltModuleDeclaration>(modules.Declarations.Count);
        var excludedFields = new HashSet<XPathNode>();
        try
        {
            foreach (var declaration in modules.Declarations)
            {
                var sink = new XsltModuleProblemSink(problems, declaration.SystemId);
                var scope = step.Scope(declaration.Element);
                ok &= XsltShadowAttributes.TryApply(declaration.Element, binding, scope, sink, statics);
                ok &= XsltUseWhen.TryIsExcluded(declaration.Element, binding, scope, sink, out var excluded, statics);
                if (excluded)
                {
                    continue;
                }

                selected.Add(declaration);
                if (XsltGlobalCompile.IsStaticGlobal(declaration.Element))
                {
                    var supplyScope = declaration.Supply is { } supply ? step.Scope(supply) : scope;
                    ok &= TryAddStatic(declaration, binding, scope, supplyScope, settings, statics, sink);
                }

                ok &= XsltShadowAttributes.TryApplyDescendants(declaration.Element, binding, scope, sink, statics);
                if (XsltElementReader.IsXslt(declaration.Element.Node, "record-type"))
                {
                    ok &= TryExcludeFields(declaration.Element, binding, scope, sink, statics, excludedFields);
                }
            }
        }
        finally
        {
            // The build of the bodies that follows begins a run of its own for the same values.
            statics.ReleaseRun();
        }

        kept = new XsltModuleSet(selected, statics, modules.Packages);
        kept.ExcludedFields.UnionWith(excludedFields);
        return ok;
    }

    // An xsl:field with a false use-when is not part of its record type (#2886).
    private static bool TryExcludeFields(
        XPathNode record,
        IQueryBinding binding,
        QueryStaticScope scope,
        XsltModuleProblemSink sink,
        XsltStaticValues statics,
        HashSet<XPathNode> excluded
    )
    {
        var ok = true;
        for (var child = record.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind != XmlNodeKind.Element || !XsltElementReader.IsXslt(child, "field"))
            {
                continue;
            }

            var field = new XPathNode(child);
            ok &= XsltUseWhen.TryIsExcluded(field, binding, scope, sink, out var drop, statics);
            if (drop)
            {
                _ = excluded.Add(field);
            }
        }

        return ok;
    }

    // A static declaration that cannot be read (no name, content form) is left to the global compile, which reports it.
    // XSLT 4.0 draft, "Supplying Package Parameters" (#2900): the select of the xsl:with-param of an xsl:use-package gives a static parameter of
    // the used package its value. It is a static expression in the scope of the using module, so it reads the static values settled so far.
    private static bool TryAddStatic(
        XsltModuleDeclaration declaration,
        IQueryBinding binding,
        QueryStaticScope scope,
        QueryStaticScope supplyScope,
        BuildSettings settings,
        XsltStaticValues statics,
        XsltModuleProblemSink problems
    )
    {
        var element = declaration.Element;
        var isParameter = XsltElementReader.IsXslt(element.Node, "param");
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var select);
        if (
            !XsltElementReader.TryGetAttribute(element, "name", out var name)
            || (!hasSelect && XsltVariableInstruction.HasContent(element))
        )
        {
            return true;
        }

        string? declared = null;
        if (XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            _ = ConstantValue.TryGetSupportedType(typeText, scope.Namespaces, out declared);
        }

        var location = XsltElementResolver.LocationOf(element, null);
        string? literal = null;
        if (isParameter && declaration.Supply is { } supply)
        {
            if (settings.Parameters.ContainsKey(name))
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.ParamUnknown,
                        $"XTSE3013: the parameter '{name}' is already bound by WithParameter, and an xsl:with-param of an xsl:use-package supplies a value for it too.",
                        location
                    )
                );
                return false;
            }

            var supplyLocation = XsltElementResolver.LocationOf(supply, null);
            if (
                statics.TryAdd(
                    binding,
                    supplyScope,
                    name,
                    null,
                    XsltElementReader.TryGetAttribute(supply, "select", out var supplied) ? supplied : "''",
                    declared,
                    in supplyLocation,
                    out var rejected
                )
            )
            {
                return true;
            }

            problems.Add(in rejected);
            return false;
        }

        if (isParameter && settings.Parameters.TryGetValue(name, out var given))
        {
            literal = given;
        }
        else if (
            isParameter
            && !hasSelect
            && XsltElementReader.TryGetAttribute(element, "required", out var required)
            && string.Equals(required, "yes", StringComparison.Ordinal)
        )
        {
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.ParamMissing,
                    $"The static parameter '{name}' has neither a default value nor a value from the caller.",
                    location
                )
            );
            return false;
        }

        if (
            statics.TryAdd(
                binding,
                scope,
                name,
                literal,
                hasSelect ? select : "''",
                declared,
                in location,
                out var found
            )
        )
        {
            return true;
        }

        problems.Add(in found);
        return false;
    }

    /// <summary>Compiles the declarations of the first pass: the globals and the decimal formats.</summary>
    /// <param name="schema">The effective schema.</param>
    /// <param name="modules">The linked modules.</param>
    /// <param name="binding">The binding that compiles the expressions.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="registry">The registry that resolves the elements, or <see langword="null"/> for the default.</param>
    /// <param name="tables">The tables of the declarations that compiled; the function table is empty.</param>
    /// <returns><see langword="true"/> when every declaration compiled and no table reported a conflict.</returns>
    internal static bool TryCompileGlobals(
        XsltOrigin schema,
        XsltModuleSet modules,
        IQueryBinding binding,
        IProblemSink problems,
        out XsltModuleTables tables,
        IXsltInstructionRegistry? registry = null
    )
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(problems);

        var step = new XsltDeclarations(schema, binding, [], AliasesOf(modules), null, modules.Statics, registry);
        return XsltModuleCompiler.TryCompile(
            Select(modules, functions: false),
            step._registry,
            step.Compile,
            problems,
            out tables,
            IsXslt3(binding),
            IsXslt4(binding)
        );
    }

    /// <summary>Compiles the functions in the scope of the plan and puts them into the tables of the first pass.</summary>
    /// <param name="schema">The effective schema.</param>
    /// <param name="modules">The linked modules.</param>
    /// <param name="binding">The binding that compiles the expressions.</param>
    /// <param name="plan">The plan over the globals of <paramref name="globals"/>.</param>
    /// <param name="globals">The tables of the first pass.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="tables">The tables with the functions.</param>
    /// <param name="registry">The registry that resolves the elements, or <see langword="null"/> for the default.</param>
    /// <returns><see langword="true"/> when every function compiled and no table reported a conflict.</returns>
    internal static bool TryCompileFunctions(
        XsltOrigin schema,
        XsltModuleSet modules,
        IQueryBinding binding,
        ScopePlan plan,
        XsltModuleTables globals,
        IProblemSink problems,
        out XsltModuleTables tables,
        IXsltInstructionRegistry? registry = null
    )
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(globals);
        ArgumentNullException.ThrowIfNull(problems);

        // The slot of a name is its index in the names of the scope: the names of the plan, and an empty entry for a slot that no name
        // of the global scope holds.
        var names = new List<string>(plan.GlobalScope.VariableNames);
        while (names.Count < plan.SlotCount)
        {
            names.Add(string.Empty);
        }

        var step = new XsltDeclarations(schema, binding, names, AliasesOf(modules), modules, null, registry, plan);
        var ok = XsltModuleCompiler.TryCompile(
            Select(modules, functions: true),
            step._registry,
            step.Compile,
            problems,
            out var compiled,
            IsXslt3(binding),
            IsXslt4(binding)
        );
        tables = new XsltModuleTables(
            compiled.Functions,
            globals.Globals,
            compiled.Keys,
            globals.DecimalFormats,
            null,
            globals.Whitespace,
            globals.GlobalContextItem,
            compiled.Accumulators,
            compiled.Templates,
            globals.PackageWhitespace
        );
        return ok;
    }

    /// <summary>
    /// Compiles the sequence constructors of the globals that have one (#1160) after the functions, in slots above theirs: a body runs
    /// lazily, possibly from inside a function call, so its slots share none with a function or with another global.
    /// </summary>
    /// <param name="schema">The effective schema.</param>
    /// <param name="modules">The linked modules.</param>
    /// <param name="binding">The binding that compiles the expressions.</param>
    /// <param name="plan">The plan over the globals of <paramref name="tables"/>.</param>
    /// <param name="tables">The tables with the functions; the result holds the compiled bodies too.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="result">The tables with the compiled bodies.</param>
    /// <param name="registry">The registry that resolves the elements, or <see langword="null"/> for the default.</param>
    /// <returns><see langword="true"/> when every body compiled.</returns>
    internal static bool TryCompileGlobalContents(
        XsltOrigin schema,
        XsltModuleSet modules,
        IQueryBinding binding,
        ScopePlan plan,
        XsltModuleTables tables,
        IProblemSink problems,
        out XsltModuleTables result,
        IXsltInstructionRegistry? registry = null
    )
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(problems);

        result = tables;
        var contents = new Dictionary<int, XsltGlobalContent>();
        var next = Math.Max(plan.SlotCount, Math.Max(tables.Functions.SlotEnd, tables.Templates.SlotEnd));
        var ok = true;
        var aliases = AliasesOf(modules);
        foreach (var written in modules.Declarations)
        {
            // The content of an xsl:with-param of an xsl:use-package is the body of the parameter it supplies (#2900).
            var declaration = written.Supply is { } supplied
                ? new XsltModuleDeclaration(
                    supplied,
                    written.SystemId,
                    written.Precedence,
                    written.FirstImported,
                    written.SupplyOwner
                )
                : written;
            if (!TryFindContentGlobal(declaration, tables, plan, out var slot))
            {
                continue;
            }

            var names = new List<string>(plan.GlobalScope.VariableNames);
            while (names.Count < next)
            {
                names.Add(string.Empty);
            }

            var step = new XsltDeclarations(schema, binding, names, aliases, modules, null, registry, plan);
            var instruction = new ContentInstruction(slot);
            var compiled = step.Compile(
                declaration,
                instruction,
                new XsltModuleProblemSink(problems, declaration.SystemId)
            );
            if (compiled is null || instruction.Content is not { } content)
            {
                ok = false;
                continue;
            }

            contents[slot] = content;
            next = Math.Max(next, content.Executable.SlotEnd);
        }

        if (contents.Count > 0)
        {
            result = new XsltModuleTables(
                tables.Functions,
                tables.Globals,
                tables.Keys,
                tables.DecimalFormats,
                contents,
                tables.Whitespace,
                tables.GlobalContextItem,
                tables.Accumulators,
                tables.Templates,
                tables.PackageWhitespace
            );
        }

        return ok;
    }

    /// <summary>Gets the first slot above the plan, the functions, the templates, and the global contents (#1593).</summary>
    /// <param name="plan">The plan of the scopes.</param>
    /// <param name="tables">The tables with the compiled bodies.</param>
    /// <returns>The slot where the locals of the instructions in a property start.</returns>
    internal static int PropertySlotBase(ScopePlan plan, XsltModuleTables tables)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(tables);

        var next = Math.Max(plan.SlotCount, Math.Max(tables.Functions.SlotEnd, tables.Templates.SlotEnd));
        foreach (var content in tables.GlobalContents.Values)
        {
            next = Math.Max(next, content.Executable.SlotEnd);
        }

        return next;
    }

    /// <summary>
    /// Compiles one XSLT instruction of a property (#855) in the scope of a rule: the instruction resolves through the registry as any
    /// instruction of a sequence constructor, and its expressions see the variables of the rule.
    /// </summary>
    /// <param name="schema">The effective schema.</param>
    /// <param name="modules">The linked modules, or <see langword="null"/> when the schema declares none.</param>
    /// <param name="binding">The binding that compiles the expressions.</param>
    /// <param name="element">The XSLT element of the property.</param>
    /// <param name="scope">The scope of the rule.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="executable">The compiled instruction when the result is <see langword="true"/>.</param>
    /// <param name="registry">The registry that resolves the elements, or <see langword="null"/> for the default.</param>
    /// <returns><see langword="true"/> when the instruction compiled.</returns>
    internal static bool TryCompilePropertyInstruction(
        XsltOrigin schema,
        XsltModuleSet? modules,
        IQueryBinding binding,
        XPathNode element,
        QueryStaticScope scope,
        IProblemSink problems,
        out XsltExecutable executable,
        IXsltInstructionRegistry? registry = null
    )
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(problems);

        executable = null!;
        var step = new XsltDeclarations(
            schema,
            binding,
            scope.VariableNames,
            modules is null ? XsltNamespaceAliasTable.Empty : AliasesOf(modules),
            modules,
            null,
            registry
        );
        if (
            !XsltElementResolver.TryResolve(
                step._registry,
                element,
                XsltPosition.Instruction,
                null,
                out var instruction,
                out var found,
                string.Equals(binding.Name, "xslt4", StringComparison.Ordinal)
            )
        )
        {
            problems.Add(in found);
            return false;
        }

        // The content of a property is not part of a module, so the roles that it names are checked here (XTSE4045, #2907).
        if (
            string.Equals(binding.Name, "xslt4", StringComparison.Ordinal)
            && !XsltSchemaRoles.CheckContent(element, modules, problems)
        )
        {
            return false;
        }

        // The namespaces declared on the element join those of the schema; the variables and the base URI are those of the rule.
        var own = step.Scope(element);
        var inner = new QueryStaticScope(
            own.Namespaces,
            scope.VariableNames,
            scope.BaseUri,
            scope.Edition,
            defaultCollation: scope.DefaultCollation,
            schemaRole: scope.SchemaRole
        );
        var compiled = step.Compile(element, instruction, inner, null, problems);
        if (compiled is null)
        {
            return false;
        }

        executable = compiled;
        return true;
    }

    // A declaration is a content global when it is a variable or param that won the table with its own element as the content source.
    private static bool TryFindContentGlobal(
        XsltModuleDeclaration declaration,
        XsltModuleTables tables,
        ScopePlan plan,
        out int slot
    )
    {
        slot = -1;
        var element = declaration.Element;
        if (
            !(
                XsltElementReader.IsXslt(element.Node, "variable")
                || XsltElementReader.IsXslt(element.Node, "param")
                || XsltElementReader.IsXslt(element.Node, "with-param")
            ) || !XsltGlobalCompile.IsTopLevel(element)
        )
        {
            return false;
        }

        foreach (var global in tables.Globals.Declarations)
        {
            if (global.ContentSource is XPathNode source && source.Equals(element))
            {
                foreach (var variable in plan.Globals)
                {
                    if (
                        variable.HasGlobalContent && string.Equals(variable.Name, global.Name, StringComparison.Ordinal)
                    )
                    {
                        slot = variable.Slot;
                        return true;
                    }
                }
            }
        }

        return false;
    }

    // Hands the compile context of the declaration element to XsltGlobalCompile; the executable it returns only marks success.
    private sealed class ContentInstruction : IXsltInstruction
    {
        private readonly int _slot;

        internal ContentInstruction(int slot) => _slot = slot;

        internal XsltGlobalContent? Content { get; private set; }

        public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "variable");

        public XsltPosition Position => XsltPosition.Declaration;

        public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
        {
            problem = default;
            executable = null!;
            if (!XsltGlobalCompile.TryCompileContent(context, _slot, out var content))
            {
                return false;
            }

            Content = content;
            executable = content.Executable;
            return true;
        }
    }

    private static bool IsXslt3(IQueryBinding binding) => QueryBindingNames.IsXslt3OrLater(binding.Name);

    private static bool IsXslt4(IQueryBinding binding) =>
        string.Equals(binding.Name, "xslt4", StringComparison.Ordinal);

    // The aliases are read before any body compiles, because a literal result element needs them; a declaration that does not read is
    // left out here and reported by its own compile.
    private static XsltNamespaceAliasTable AliasesOf(XsltModuleSet modules)
    {
        var aliases = new List<(XsltNamespaceAliasDeclaration, int)>();
        foreach (var declaration in modules.Declarations)
        {
            if (
                XsltElementReader.IsXslt(declaration.Element.Node, "namespace-alias")
                && XsltNamespaceAliasInstruction.TryRead(declaration.Element, out var alias, out _)
            )
            {
                aliases.Add((alias, declaration.Precedence));
            }
        }

        return aliases.Count == 0 ? XsltNamespaceAliasTable.Empty : new XsltNamespaceAliasTable(aliases);
    }

    // The second pass holds the declarations that are compiled in the scope of the plan: the functions, the templates, the modes, the attribute sets, the accumulators, and the keys.
    private static XsltModuleSet Select(XsltModuleSet modules, bool functions)
    {
        var selected = new List<XsltModuleDeclaration>(modules.Declarations.Count);
        foreach (var declaration in modules.Declarations)
        {
            var node = declaration.Element.Node;
            if (
                (
                    XsltElementReader.IsXslt(node, "function")
                    || XsltElementReader.IsXslt(node, "record-type")
                    || XsltElementReader.IsXslt(node, "template")
                    || XsltElementReader.IsXslt(node, "mode")
                    || XsltElementReader.IsXslt(node, "attribute-set")
                    || XsltElementReader.IsXslt(node, "accumulator")
                    || XsltElementReader.IsXslt(node, "key")
                ) == functions
            )
            {
                selected.Add(declaration);
            }
        }

        return new XsltModuleSet(selected, modules.Statics, modules.Packages);
    }

    // A declaration of a used package compiles with the binding and the template signatures of its package, which see what the
    // package declares and accepted and nothing of the principal module (DEF-13).
    private XsltExecutable? Compile(
        XsltModuleDeclaration declaration,
        IXsltInstruction instruction,
        IProblemSink problems
    )
    {
        if (declaration.Owner.Length == 0 || _modules is null)
        {
            return Compile(
                declaration.Element,
                instruction,
                Scope(declaration.Element),
                declaration.SystemId,
                problems
            );
        }

        var saved = EnterOwner(declaration.Owner);

        try
        {
            return Compile(
                declaration.Element,
                instruction,
                Scope(declaration.Element),
                declaration.SystemId,
                problems
            );
        }
        finally
        {
            LeaveOwner(saved);
        }
    }

    // Compiles in the view of an owner: its binding, its template signatures, the globals it reads, and the attribute sets it names.
    private (
        IQueryBinding Binding,
        XsltTemplateSignatures Templates,
        IReadOnlyList<string> Names,
        string Owner
    ) EnterOwner(string owner)
    {
        var saved = (_binding, _templates, _variableNames, _attributeSets!.Owner);
        if (_modules!.OwnerBindings is { } owners && owners.TryGetValue(owner, out var own))
        {
            _binding = own;
        }

        if (!_ownerTemplates.TryGetValue(owner, out var signatures))
        {
            signatures = XsltTemplateSignatures.Create(_modules, _schema.Namespaces, owner);
            _ownerTemplates.Add(owner, signatures);
        }

        _templates = signatures;
        _variableNames = NamesOf(owner);
        _attributeSets.Owner = owner;
        return saved;
    }

    private void LeaveOwner(
        (IQueryBinding Binding, XsltTemplateSignatures Templates, IReadOnlyList<string> Names, string Owner) saved
    )
    {
        _binding = saved.Binding;
        _templates = saved.Templates;
        _variableNames = saved.Names;
        _attributeSets!.Owner = saved.Owner;
    }

    // The slots of the global variables that an owner of a package reads (#2344): the ones it declared or accepted, under the names it
    // writes for them; every other slot, also that of a variable of the principal module, stays hidden.
    private IReadOnlyList<string> NamesOf(string owner)
    {
        if (_plan is null)
        {
            return _variableNames;
        }

        if (!_ownerNames.TryGetValue(owner, out var names))
        {
            var visible = new string[_variableNames.Count];
            for (var i = 0; i < visible.Length; i++)
            {
                visible[i] = string.Empty;
            }

            if (_modules?.Packages?.GlobalNamesOf(owner) is { } view)
            {
                foreach (var global in _plan.Globals)
                {
                    if (global.Slot < visible.Length && view.TryGetValue(global.Name, out var written))
                    {
                        visible[global.Slot] = written;
                    }
                }
            }

            names = visible;
            _ownerNames.Add(owner, names);
        }

        return names;
    }

    private bool IsEnclosedTemplate(XPathNode child) =>
        string.Equals(_binding.Name, "xslt4", StringComparison.Ordinal)
        && XsltElementReader.IsXslt(child.Node, "template")
        && !child.Node.Parent.IsEmpty
        && XsltElementReader.IsXslt(child.Node.Parent, "mode");

    private XsltExecutable? Compile(
        XPathNode element,
        IXsltInstruction instruction,
        QueryStaticScope scope,
        string? systemId,
        IProblemSink problems
    )
    {
        scope = XsltStandardScope.Apply(element, scope, _binding);
        if (!XsltStandardScope.CheckDefaultCollation(element, scope, _binding, problems))
        {
            return null;
        }

        if (!XsltUnreadAttributes.Check(element, _binding, systemId, problems))
        {
            return null;
        }

        XsltExecutable? Child(XPathNode child, QueryStaticScope inner)
        {
            if (
                !XsltElementResolver.TryResolve(
                    _registry,
                    child,
                    // The xsl:template children of an xsl:mode are declarations (XSLT 4.0 enclosing modes).
                    IsEnclosedTemplate(child) ? XsltPosition.Declaration : XsltPosition.Instruction,
                    systemId,
                    out var resolved,
                    out var found,
                    string.Equals(_binding.Name, "xslt4", StringComparison.Ordinal)
                )
            )
            {
                problems.Add(in found);
                return null;
            }

            return Compile(child, resolved, inner, systemId, problems);
        }

        var context = new XsltCompileContext(
            element,
            scope,
            child => Child(child, scope),
            problems,
            _binding,
            Child,
            _attributeSets,
            _aliases,
            _templates,
            _statics,
            _attributeSets?.Owner ?? XsltPackageViews.Principal
        )
        {
            Accumulators = AccumulatorsOf(_attributeSets?.Owner ?? XsltPackageViews.Principal),
        };
        if (instruction.TryCompile(context, out var executable, out var problem))
        {
            return executable;
        }

        // A default problem means that the instruction reported its problems through the context.
        if (problem.Code != default)
        {
            problems.Add(in problem);
        }

        return null;
    }

    // The accumulators of a package are private to it, as in the runtime lookup (XsltKeyTable.OwnerName).
    private IReadOnlyList<(XPathQName Name, XPathNode Element)> AccumulatorsOf(string owner)
    {
        if (_modules is null)
        {
            return [];
        }

        var package = XsltPackageViews.PackageOf(owner);
        if (!_accumulators.TryGetValue(package, out var declared))
        {
            var found = new List<(XPathQName Name, XPathNode Element)>();
            foreach (var declaration in _modules.Declarations)
            {
                if (
                    XsltElementReader.IsXslt(declaration.Element.Node, "accumulator")
                    && string.Equals(XsltPackageViews.PackageOf(declaration.Owner), package, StringComparison.Ordinal)
                    && XsltUseAccumulators.TryExpand(
                        declaration.Element,
                        XsltElementReader.NameOrEmpty(declaration.Element).Trim(),
                        out var name
                    )
                )
                {
                    found.Add((name, declaration.Element));
                }
            }

            declared = found;
            _accumulators.Add(package, declared);
        }

        return declared;
    }

    // Compiles an xsl:attribute of an attribute set in the module of the set. The set sees the globals and no local variable of the
    // instruction that uses it, so the slots above the globals stay reserved and their names are hidden.
    private bool TryCompileAttribute(
        XPathNode attribute,
        string? systemId,
        string owner,
        List<string> names,
        IProblemSink problems,
        out XsltExecutable? executable
    )
    {
        // A set of a used package that the using module reaches compiles in the view of its package, not of the module that uses it (#2344).
        var enter = owner.Length != 0 && !string.Equals(owner, _attributeSets!.Owner, StringComparison.Ordinal);
        var saved = enter ? EnterOwner(owner) : default;
        try
        {
            return CompileAttribute(attribute, systemId, names, problems, out executable, enter);
        }
        finally
        {
            if (enter)
            {
                LeaveOwner(saved);
            }
        }
    }

    private bool CompileAttribute(
        XPathNode attribute,
        string? systemId,
        List<string> names,
        IProblemSink problems,
        out XsltExecutable? executable,
        bool otherOwner
    )
    {
        executable = null;
        var sink = new XsltModuleProblemSink(problems, systemId);
        var outer = Scope(attribute);
        var visible = new string[names.Count];
        for (var i = 0; i < visible.Length; i++)
        {
            visible[i] = i < _variableNames.Count ? (otherOwner ? _variableNames[i] : names[i]) : string.Empty;
        }

        var scope = new QueryStaticScope(
            outer.Namespaces,
            visible,
            outer.BaseUri,
            outer.Edition,
            defaultElementNamespace: outer.DefaultElementNamespace,
            defaultCollation: outer.DefaultCollation,
            schemaRole: outer.SchemaRole
        );
        if (!XsltUseWhen.TryIsExcluded(attribute, _binding, scope, sink, out var excluded, _statics))
        {
            return false;
        }

        if (excluded)
        {
            return true;
        }

        if (
            !XsltElementResolver.TryResolve(
                _registry,
                attribute,
                XsltPosition.Instruction,
                systemId,
                out var instruction,
                out var found
            )
        )
        {
            sink.Add(in found);
            return false;
        }

        executable = Compile(attribute, instruction, scope, systemId, sink);
        return executable is not null;
    }

    // The condition of an xsl:include or xsl:import runs on the binding the schema names, before the schema is compiled: it sees no
    // variable, so a static parameter or variable is not part of it. A binding that is not registered is reported by the compiler.
    internal static XsltReferenceCondition? ReferenceCondition(SchematronSchema schema) =>
        PipelineBindings.Registry.TryResolve(schema, out var binding, out _)
            ? (XPathNode element, string? systemId, IProblemSink sink, out bool excluded) =>
                XsltUseWhen.TryIsExcluded(
                    element,
                    binding,
                    Scope(schema, element, []),
                    new XsltModuleProblemSink(sink, systemId),
                    out excluded
                )
            : null;

    // The shadow attributes of a module root (#3035) are evaluated on the binding the schema names, before the module is linked. The
    // root has no preceding declaration, so no static parameter or variable is in scope; the bindings in scope at the root apply.
    internal static XsltRootShadow? RootShadow(SchematronSchema schema) =>
        PipelineBindings.Registry.TryResolve(schema, out var binding, out _) ? RootShadow(schema, binding) : null;

    internal static XsltRootShadow RootShadow(XsltOrigin origin, IQueryBinding binding) =>
        (XPathNode root, string? systemId, IProblemSink sink) =>
            XsltShadowAttributes.TryApply(
                root,
                binding,
                Scope(origin, root, []),
                new XsltModuleProblemSink(sink, systemId),
                null
            );

    // The shadow attributes of an xsl:package-location are evaluated while the modules are linked (#3078), over the static values of
    // the declarations before it.
    // ponytail: the static values are evaluated again for every such location; keep one XsltStaticValues in the linker if that matters.
    internal static XsltLocationShadow? LocationShadow(SchematronSchema schema, BuildSettings settings) =>
        PipelineBindings.Registry.TryResolve(schema, out var binding, out _)
            ? LocationShadow(schema, binding, settings)
            : null;

    internal static XsltLocationShadow LocationShadow(
        XsltOrigin origin,
        IQueryBinding binding,
        BuildSettings settings
    ) =>
        (location, preceding, systemId, problems) =>
        {
            var step = new XsltDeclarations(origin, binding, [], XsltNamespaceAliasTable.Empty);
            var statics = new XsltStaticValues(XsltStaticValues.DefaultWorkUnits, settings.CancellationToken);
            var ok = true;
            try
            {
                foreach (var declaration in preceding)
                {
                    var sink = new XsltModuleProblemSink(problems, declaration.SystemId);
                    var scope = step.Scope(declaration.Element);
                    ok &= XsltShadowAttributes.TryApply(declaration.Element, binding, scope, sink, statics);
                    ok &= XsltUseWhen.TryIsExcluded(
                        declaration.Element,
                        binding,
                        scope,
                        sink,
                        out var excluded,
                        statics
                    );
                    if (!excluded && XsltGlobalCompile.IsStaticGlobal(declaration.Element))
                    {
                        var supplyScope = declaration.Supply is { } supply ? step.Scope(supply) : scope;
                        ok &= TryAddStatic(declaration, binding, scope, supplyScope, settings, statics, sink);
                    }
                }

                return ok
                    && XsltShadowAttributes.TryApply(
                        location,
                        binding,
                        step.Scope(location),
                        new XsltModuleProblemSink(problems, systemId),
                        statics
                    );
            }
            finally
            {
                statics.ReleaseRun();
            }
        };

    // The prefixes of the schema, overridden by the bindings in scope at the declaration, which a module declares for itself.
    private QueryStaticScope Scope(XPathNode element) => Scope(_schema, element, _variableNames);

    internal static QueryStaticScope Scope(XsltOrigin schema, XPathNode element, IReadOnlyList<string> variableNames)
    {
        ArgumentNullException.ThrowIfNull(element.Tree);

        var names = element.Tree.Names;
        // The fixed-namespaces attribute of the module (XSLT 4.0) is the whole set of bindings of its expressions: neither the
        // prefixes of the schema nor the in-scope namespaces of the element add to it.
        List<SchematronNamespace> namespaces;
        if (XsltFixedNamespaces.Of(element) is { } fixedNamespaces)
        {
            namespaces = new List<SchematronNamespace>(fixedNamespaces.Bindings.Count);
            foreach (var binding in fixedNamespaces.Bindings)
            {
                if (!string.Equals(binding.Key, "xml", StringComparison.Ordinal))
                {
                    namespaces.Add(new SchematronNamespace(schema.Location, binding.Key, binding.Value));
                }
            }
        }
        else
        {
            namespaces = new List<SchematronNamespace>(schema.Namespaces);
            for (var ns = element.Node.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
            {
                var prefix = ns.Name.Local.IsEmpty ? string.Empty : names.GetString(ns.Name.Local);
                if (prefix.Length > 0 && !string.Equals(prefix, "xml", StringComparison.Ordinal))
                {
                    namespaces.Add(new SchematronNamespace(schema.Location, prefix, ns.StringValue));
                }
            }
        }

        // The base of the element: an xml:base on it or an ancestor, composed over the document URI of its tree (#1499).
        var baseUri = UriReference.AbsoluteOrNull(element.Node.BaseUriString) ?? schema.Location.Source;
        return new QueryStaticScope(namespaces, variableNames, baseUri, schema.Edition);
    }
}
