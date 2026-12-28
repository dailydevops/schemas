namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.AttributeSets;
using NetEvolve.Schemas.Schematron.Xslt.ContextItem;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Globals;
using NetEvolve.Schemas.Schematron.Xslt.ImportSchema;
using NetEvolve.Schemas.Schematron.Xslt.ItemTypes;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.Schematron.Xslt.Library.Formatting;
using NetEvolve.Schemas.Schematron.Xslt.NamespaceAliases;
using NetEvolve.Schemas.Schematron.Xslt.RecordTypes;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Schematron.Xslt.Whitespace;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Compiles the declarations of a <see cref="XsltModuleSet"/> and merges them into the function, global, key, and decimal format tables with the
/// import precedence of their placement (XSLT 2.0 sections 3.10.2, 9.5, 10.3, and 16.3). The registry classifies every element as a
/// declaration, so an XSLT element that is not registered, such as <c>xsl:apply-templates</c>, is the unsupported-construct error located
/// in the module that holds it. A declaration that the registry knows but no table takes is reported the same way.
/// </summary>
/// <remarks>
/// A module that is placed twice is compiled once and added at each placement, so the two ranks decide and no duplicate is raised;
/// a key has no precedence and is added once.
/// Every declaration is compiled, also one that a declaration of a higher precedence shadows, because a static error in a module is
/// an error of the stylesheet. Two declarations of one function or one global at the same precedence are the errors of the tables
/// (XTSE0770 and XTSE0630); this step adds the modules of both declarations to the message and the module to the location, which
/// the tables cannot know. The attribute <see langword="override"/> of <c>xsl:function</c> is not read: the issue and design #150 EP-14 give
/// the declaration of the higher precedence the win in every case.
/// </remarks>
internal static class XsltModuleCompiler
{
    /// <summary>Compiles the declarations and merges them.</summary>
    /// <param name="set">The linked declarations.</param>
    /// <param name="registry">The registry that classifies the elements.</param>
    /// <param name="compile">The compile step of the schema.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="tables">The tables of the declarations that compiled, also when the result is <see langword="false"/>.</param>
    /// <param name="xslt3">Whether the binding is <c>xslt3</c> or later, which checks the decimal formats with the 3.1 picture rules.</param>
    /// <param name="xslt4">Whether the binding is <c>xslt4</c>, which checks them with the 4.0 picture rules.</param>
    /// <returns><see langword="true"/> when every declaration compiled and no table reported a conflict.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    internal static bool TryCompile(
        XsltModuleSet set,
        IXsltInstructionRegistry registry,
        XsltDeclarationCompiler compile,
        IProblemSink problems,
        out XsltModuleTables tables,
        bool xslt3 = false,
        bool xslt4 = false
    )
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(compile);
        ArgumentNullException.ThrowIfNull(problems);

        var functions = new XsltFunctionTableBuilder();
        var templates = new XsltTemplateTableBuilder();
        var globals = new XsltGlobalTableBuilder();
        var keys = new List<XsltKeyComponent>();
        var decimals = new XsltDecimalFormatTableBuilder(xslt3, xslt4);
        var whitespace = new Dictionary<string, XsltWhitespaceTable.Builder>(StringComparer.Ordinal);
        var contextItems = new List<XsltGlobalContextItemDeclaration>();
        var accumulators = new XsltAccumulatorTableBuilder();
        var compiled = new Dictionary<XPathNode, XsltExecutable?>();
        var winners = new Dictionary<string, Winner>(StringComparer.Ordinal);
        var aliases = new List<(XsltModuleDeclaration Declaration, XsltNamespaceAliasDeclaration Alias)>();
        var ok = true;
        foreach (var declaration in set.Declarations)
        {
            var first = !compiled.TryGetValue(declaration.Element, out var executable);
            if (first)
            {
                executable = Compile(declaration, registry, compile, problems);
                compiled.Add(declaration.Element, executable);
            }

            if (executable is XsltNamespaceAliasDeclaration alias)
            {
                aliases.Add((declaration, alias));
            }

            XsltGlobalDeclaration? supply = null;
            if (declaration.Supply is { } supplied && executable is not null)
            {
                // The xsl:with-param is read as the declaration of the parameter: the same rules for name, select, and as.
                var supplier = new XsltModuleDeclaration(
                    supplied,
                    declaration.SystemId,
                    declaration.Precedence,
                    declaration.FirstImported,
                    declaration.SupplyOwner
                );
                supply = Compile(supplier, registry, compile, problems, declaration.Element) as XsltGlobalDeclaration;
                if (supply is null)
                {
                    ok = false;
                    continue;
                }
            }

            ok &=
                executable is not null
                && Merge(
                    declaration,
                    executable,
                    first,
                    functions,
                    templates,
                    globals,
                    keys,
                    decimals,
                    whitespace,
                    contextItems,
                    accumulators,
                    winners,
                    set.Packages,
                    problems,
                    supply,
                    declaration.SupplyOwner
                );
        }

        ok &= templates.CheckEnclosingModes(problems);
        ok &= decimals.TryBuild(problems, out var formats);
        ok &= CheckAliases(aliases, problems);
        tables = new XsltModuleTables(
            functions.Build(),
            globals.Build(),
            XsltKeyTable.Create(keys),
            formats,
            null,
            whitespace.TryGetValue(string.Empty, out var principalWhitespace) ? principalWhitespace.Build() : null,
            contextItems.Count > 0 ? contextItems[0] : null,
            accumulators.Build(),
            templates.Build(set.Packages),
            PackageTables(whitespace)
        );
        return ok;
    }

    private static Dictionary<string, XsltWhitespaceTable> PackageTables(
        Dictionary<string, XsltWhitespaceTable.Builder> builders
    )
    {
        var tables = new Dictionary<string, XsltWhitespaceTable>(StringComparer.Ordinal);
        foreach (var pair in builders)
        {
            if (pair.Key.Length > 0)
            {
                tables.Add(pair.Key, pair.Value.Build());
            }
        }

        return tables;
    }

    // XTSE0810: two declarations for one namespace at the highest import precedence of that namespace. A module that is placed twice at
    // one rank is one declaration.
    private static bool CheckAliases(
        List<(XsltModuleDeclaration Declaration, XsltNamespaceAliasDeclaration Alias)> aliases,
        IProblemSink problems
    )
    {
        var ok = true;
        var highest = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (declaration, alias) in aliases)
        {
            highest[alias.StylesheetUri] = highest.TryGetValue(alias.StylesheetUri, out var known)
                ? Math.Max(known, declaration.Precedence)
                : declaration.Precedence;
        }

        var first = new Dictionary<string, XsltModuleDeclaration>(StringComparer.Ordinal);
        foreach (var (declaration, alias) in aliases)
        {
            if (declaration.Precedence != highest[alias.StylesheetUri])
            {
                continue;
            }

            if (!first.TryGetValue(alias.StylesheetUri, out var other))
            {
                first.Add(alias.StylesheetUri, declaration);
            }
            else if (!other.Element.Equals(declaration.Element))
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.AttributeInvalid,
                        $"The namespace '{alias.StylesheetUri}' has two xsl:namespace-alias declarations of the same import precedence, in {DescribeModule(other.SystemId)} and {DescribeModule(declaration.SystemId)}.",
                        XsltElementResolver.LocationOf(declaration.Element, declaration.SystemId),
                        "XTSE0810"
                    )
                );
                ok = false;
            }
        }

        return ok;
    }

    private static XsltExecutable? Compile(
        XsltModuleDeclaration declaration,
        IXsltInstructionRegistry registry,
        XsltDeclarationCompiler compile,
        IProblemSink problems,
        XPathNode? resolveAs = null
    )
    {
        if (
            !XsltElementResolver.TryResolve(
                registry,
                resolveAs ?? declaration.Element,
                XsltPosition.Declaration,
                declaration.SystemId,
                out var instruction,
                out var found
            )
        )
        {
            problems.Add(in found);
            return null;
        }

        return compile(declaration, instruction, new XsltModuleProblemSink(problems, declaration.SystemId));
    }

    private static bool Merge(
        XsltModuleDeclaration declaration,
        XsltExecutable executable,
        bool first,
        XsltFunctionTableBuilder functions,
        XsltTemplateTableBuilder templates,
        XsltGlobalTableBuilder globals,
        List<XsltKeyComponent> keys,
        XsltDecimalFormatTableBuilder decimals,
        Dictionary<string, XsltWhitespaceTable.Builder> whitespace,
        List<XsltGlobalContextItemDeclaration> contextItems,
        XsltAccumulatorTableBuilder accumulators,
        Dictionary<string, Winner> winners,
        XsltPackageViews? packages,
        IProblemSink problems,
        XsltGlobalDeclaration? supply = null,
        string supplyOwner = XsltPackageViews.Principal
    )
    {
        SchematronProblem problem;
        string key;
        switch (executable)
        {
            case XsltFunctionDeclaration function:
                var name = function.Component.Name;
                function.Component.Owner = declaration.Owner;
                // One key per arity of the range, so a conflict names the module of the declaration that holds the same arity.
                var prefix = $"{declaration.Owner}|f|{name.NamespaceName}|{name.LocalName}|";
                var range = function.Component;
                key = prefix + range.MinArity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                for (var arity = range.MinArity; arity <= range.Arity; arity++)
                {
                    var arityKey = prefix + arity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (winners.ContainsKey(arityKey))
                    {
                        key = arityKey;
                        break;
                    }
                }

                if (functions.TryAdd(function.Component, declaration.Precedence, out problem))
                {
                    for (var arity = range.MinArity; arity <= range.Arity; arity++)
                    {
                        Track(
                            winners,
                            prefix + arity.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            declaration
                        );
                    }

                    return true;
                }

                break;
            case XsltRecordTypeDeclaration record:
                // The record type is in the table of the named types; the constructors are functions of the module (#2886).
                problem = default;
                key = string.Empty;
                functions.Reserve(record.SlotEnd);
                foreach (var constructor in record.Constructors)
                {
                    constructor.Owner = declaration.Owner;
                    key =
                        $"{declaration.Owner}|f|{constructor.Name.NamespaceName}|{constructor.Name.LocalName}|{constructor.Arity}";
                    if (!functions.TryAdd(constructor, declaration.Precedence, out problem))
                    {
                        break;
                    }

                    Track(winners, key, declaration);
                    key = string.Empty;
                }

                if (key.Length == 0)
                {
                    return true;
                }

                break;
            case XsltTemplateDeclaration template:
                template.Component.Owner = declaration.Owner;
                if (template.Component.Match is not null)
                {
                    templates.AddMatch(template.Component, declaration.Precedence, declaration.FirstImported);
                }

                if (template.Component.Name is not { } templateName)
                {
                    return true;
                }

                key = $"{declaration.Owner}|t|{templateName.NamespaceName}|{templateName.LocalName}";
                if (templates.TryAdd(template.Component, declaration.Precedence, out problem))
                {
                    Track(winners, key, declaration);
                    return true;
                }

                break;
            case XsltModeDeclaration mode:
                key = $"{declaration.Owner}|m|{mode.Component.Key}";
                if (templates.TryAddMode(mode.Component, declaration.Precedence, out problem, declaration.Owner))
                {
                    Track(winners, key, declaration);
                    foreach (var enclosed in mode.Templates)
                    {
                        enclosed.Component.Owner = declaration.Owner;
                        templates.AddMatch(enclosed.Component, declaration.Precedence, declaration.FirstImported);
                    }

                    return true;
                }

                break;
            case XsltGlobalDeclaration declared:
                // A global of a used package is planned under a key of its owner, so it meets no global of another owner.
                var global =
                    declaration.Owner.Length == 0
                        ? declared
                        : declared.ForOwner(declaration.Owner, packages, supply, supplyOwner);
                key = $"g|{global.Name.NamespaceName}|{global.Name.LocalName}";
                if (globals.TryAdd(global, declaration.Precedence, out problem))
                {
                    Track(winners, key, declaration);
                    return true;
                }

                break;
            case XsltAccumulatorDeclaration accumulator:
                // An accumulator of a used package is private to it: its name lives under the package, as a key name does.
                if (declaration.Owner.Length != 0)
                {
                    accumulator.Component.Name = XsltKeyTable.OwnerName(
                        XsltPackageViews.PackageOf(declaration.Owner),
                        accumulator.Component.Name
                    );
                }

                key = $"a|{accumulator.Component.Name.NamespaceName}|{accumulator.Component.Name.LocalName}";
                if (accumulators.TryAdd(accumulator.Component, declaration.Precedence, out problem))
                {
                    Track(winners, key, declaration);
                    return true;
                }

                break;
            case XsltKeyDeclaration keyDeclaration:
                // A key has no precedence: a module placed twice adds it once, or the key list would hold identical duplicates.
                if (first)
                {
                    keyDeclaration.Component.Name = XsltKeyTable.OwnerName(
                        XsltPackageViews.PackageOf(declaration.Owner),
                        keyDeclaration.Component.Name
                    );
                    keys.Add(keyDeclaration.Component);
                }

                return true;
            case XsltDecimalFormatDeclaration format:
                // The formats of one name merge attribute by attribute with the precedence, so every placement is added.
                format.Name = XsltDecimalFormatTable.OwnerName(
                    XsltPackageViews.PackageOf(declaration.Owner),
                    format.Name
                );
                decimals.Add(format, declaration.Precedence);
                return true;
            case XsltImportSchemaDeclaration:
                // The schema is imported by the build before any expression compiles (#23).
                return true;
            case XsltAttributeSetDeclaration:
                // The sets of a name merge when an instruction uses them, from the table of the module set (#34).
                return true;
            case XsltSerializationDeclaration:
                // Parsed and checked, then ignored: nothing applies the serialization declarations to the SVRL output (#33).
                return true;
            case XsltItemTypeDeclaration:
                // The table that the sequence types read is built before the bodies compile (#2887).
                return true;
            case XsltNamespaceAliasDeclaration:
                // The table that the literal result elements read is built before the bodies compile; the conflicts are checked at the end.
                return true;
            case XsltWhitespaceDeclaration stripping:
                // Every placement is added, so the precedence of each decides; the table resolves the match of an element name.
                // A declaration in a used package belongs to the package: it applies to the documents that the package loads only (#2344).
                var package = XsltPackageViews.PackageOf(declaration.Owner);
                if (!whitespace.TryGetValue(package, out var table))
                {
                    whitespace.Add(package, table = new XsltWhitespaceTable.Builder());
                }

                table.Add(stripping, declaration.Precedence);
                return true;
            case XsltGlobalContextItemDeclaration contextItem:
                // A module placed twice is the same declaration; a second declaration element is XTSE3087.
                if (!first)
                {
                    return true;
                }

                if (contextItems.Count == 0)
                {
                    contextItems.Add(contextItem);
                    return true;
                }

                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.ElementMisplaced,
                        $"The stylesheet declares more than one xsl:global-context-item; the second is in {DescribeModule(declaration.SystemId)} (XTSE3087).",
                        XsltElementResolver.LocationOf(declaration.Element, declaration.SystemId),
                        "XTSE3087"
                    )
                );
                return false;
            default:
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.XsltUnsupported,
                        $"The XSLT declaration '{Describe(declaration)}' in {DescribeModule(declaration.SystemId)} is not supported.",
                        XsltElementResolver.LocationOf(declaration.Element, declaration.SystemId)
                    )
                );
                return false;
        }

        // A duplicate at one precedence: the table kept the declaration that is tracked, so the message names both modules.
        var other = winners[key];
        problems.Add(
            new SchematronProblem(
                problem.Code,
                $"{problem.Message} The declarations are in {DescribeModule(other.SystemId)} and {DescribeModule(declaration.SystemId)}.",
                new DocumentLocation(
                    problem.Location.Source ?? declaration.SystemId,
                    problem.Location.Line,
                    problem.Location.Column,
                    problem.Location.Offset
                ),
                problem.Constraint
            )
        );
        return false;
    }

    private static void Track(Dictionary<string, Winner> winners, string key, XsltModuleDeclaration declaration)
    {
        if (!winners.TryGetValue(key, out var existing) || declaration.Precedence > existing.Precedence)
        {
            winners[key] = new Winner(declaration.Precedence, declaration.SystemId);
        }
    }

    private static string Describe(XsltModuleDeclaration declaration)
    {
        var element = declaration.Element;
        ArgumentNullException.ThrowIfNull(element.Tree);

        var node = element.Node;
        return $"xsl:{element.Tree.Names.GetString(node.Name.Local)}";
    }

    private static string DescribeModule(string? systemId) =>
        systemId is null ? "the principal module" : $"module '{systemId}'";

    private readonly struct Winner
    {
        internal Winner(int precedence, string? systemId)
        {
            Precedence = precedence;
            SystemId = systemId;
        }

        internal int Precedence { get; }

        internal string? SystemId { get; }
    }
}
