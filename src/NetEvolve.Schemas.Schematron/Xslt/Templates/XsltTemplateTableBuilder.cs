namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Collects the templates of one schema. A matching template is added in declaration order, and the choice among them is made per node
/// at run time. Two named templates with the same expanded name at the same import precedence are the static error XTSE0660; the one of the higher precedence wins, and one of a lower precedence is ignored (XSLT 2.0 section 10.1).
/// </summary>
internal sealed class XsltTemplateTableBuilder
{
    private readonly Dictionary<
        (string Owner, XPathQName Name),
        (XsltTemplateComponent Template, int Precedence)
    > _byName = [];
    private readonly List<XsltMatchRule> _rules = [];
    private readonly Dictionary<string, (XsltModeComponent Mode, int Precedence)> _modes = [];
    private readonly Dictionary<string, List<(XsltModeComponent Mode, int Precedence)>> _modeDeclarations = [];

    /// <summary>Adds a matching template to the rules; the same template at the same precedence is added once.</summary>
    /// <param name="template">The template; its match pattern is set.</param>
    /// <param name="precedence">The import precedence of its module; a higher number wins.</param>
    /// <param name="firstImported">The lowest precedence of the modules its module imports, or <see langword="null"/> for none.</param>
    internal void AddMatch(XsltTemplateComponent template, int precedence, int? firstImported = null)
    {
        ArgumentNullException.ThrowIfNull(template);

        foreach (var rule in _rules)
        {
            if (ReferenceEquals(rule.Template, template) && rule.Precedence == precedence)
            {
                return;
            }
        }

        _rules.Add(new XsltMatchRule(template, precedence, _rules.Count, firstImported));
    }

    /// <summary>Adds an <c>xsl:mode</c> declaration; the declaration of the higher precedence wins.</summary>
    /// <param name="mode">The mode.</param>
    /// <param name="precedence">The import precedence of its module; a higher number wins.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>: NES3200 with <c>XTSE0545</c>.</param>
    /// <param name="owner">The package that declared the mode, empty for the stylesheet: the modes of a package are private to it.</param>
    /// <returns><see langword="false"/> when a declaration of the same mode and precedence sets other values.</returns>
    internal bool TryAddMode(XsltModeComponent mode, int precedence, out SchematronProblem problem, string owner = "")
    {
        ArgumentNullException.ThrowIfNull(mode);

        problem = default;
        var key = XsltTemplateTable.ModeKey(owner, mode.Key);
        if (!_modeDeclarations.TryGetValue(key, out var declarations))
        {
            _modeDeclarations[key] = declarations = [];
        }

        if (!declarations.Contains((mode, precedence)))
        {
            declarations.Add((mode, precedence));
        }

        if (!_modes.TryGetValue(key, out var existing))
        {
            _modes[key] = (mode, precedence);
            return true;
        }

        // Per attribute (XSLT 3.0 6.6.1): the higher precedence wins, equal precedences must agree.
        // Limit: one precedence is kept per mode, the highest seen.
        if (precedence > existing.Precedence)
        {
            _modes[key] = (existing.Mode.Overlay(mode), precedence);
            return true;
        }

        if (existing.Precedence != precedence)
        {
            _modes[key] = (mode.Overlay(existing.Mode), existing.Precedence);
            return true;
        }

        if (existing.Mode.Agrees(mode))
        {
            _modes[key] = (existing.Mode.Overlay(mode), precedence);
            return true;
        }

        problem = new SchematronProblem(
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The mode '{mode.Key}' is declared more than once at the same import precedence with different attributes; the other declaration is at line {existing.Mode.Location.Line}.",
            mode.Location,
            "XTSE0545"
        );
        return false;
    }

    /// <summary>
    /// Checks the rules of enclosing modes that span declarations (XSLT 4.0 draft): no template outside the mode is applicable to it
    /// (XTSE4020), and no other declaration of the mode has the same import precedence (XTSE4025).
    /// </summary>
    /// <param name="problems">Receives the problems.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal bool CheckEnclosingModes(IProblemSink problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        var ok = true;
        var enclosing = new Dictionary<(string Owner, string Mode), int>();
        foreach (var rule in _rules)
        {
            if (rule.Template.EnclosingMode is { } mode)
            {
                enclosing[(rule.Template.Owner, mode)] = rule.Precedence;
            }
        }

        if (enclosing.Count == 0)
        {
            return true;
        }

        foreach (var rule in _rules)
        {
            var template = rule.Template;
            if (template.EnclosingMode is not null)
            {
                continue;
            }

            foreach (var mode in template.Modes ?? [XsltModes.Default])
            {
                if (
                    enclosing.ContainsKey((template.Owner, mode))
                    || (mode == XsltModes.All && HasEnclosingIn(enclosing, template.Owner))
                )
                {
                    problems.Add(
                        new SchematronProblem(
                            SchematronDiagnosticCodes.AttributeInvalid,
                            $"The template at line {template.Location.Line} is applicable to the enclosing mode '{(mode == XsltModes.All ? "#all" : mode)}', which holds its own template rules.",
                            template.Location,
                            "XTSE4020"
                        )
                    );
                    ok = false;
                    break;
                }
            }
        }

        foreach (var pair in enclosing)
        {
            var key = XsltTemplateTable.ModeKey(pair.Key.Owner, pair.Key.Mode);
            if (!_modeDeclarations.TryGetValue(key, out var declarations))
            {
                continue;
            }

            var same = declarations.FindAll(d => d.Precedence == pair.Value);
            if (same.Count > 1)
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.AttributeInvalid,
                        $"The enclosing mode '{pair.Key.Mode}' is declared more than once at the same import precedence.",
                        same[same.Count - 1].Mode.Location,
                        "XTSE4025"
                    )
                );
                ok = false;
            }
        }

        return ok;
    }

    private static bool HasEnclosingIn(Dictionary<(string Owner, string Mode), int> enclosing, string owner)
    {
        foreach (var (candidateOwner, _) in enclosing.Keys)
        {
            if (candidateOwner == owner)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Adds a template.</summary>
    /// <param name="template">The template; it has a name.</param>
    /// <param name="precedence">The import precedence of its module; a higher number wins.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>: NES3200 with <c>XTSE0660</c>.</param>
    /// <returns><see langword="false"/> when a template of the same name and precedence is already added.</returns>
    internal bool TryAdd(XsltTemplateComponent template, int precedence, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(template);

        problem = default;
        var key = (template.Owner, template.Name!.Value);
        if (!_byName.TryGetValue(key, out var existing) || precedence > existing.Precedence)
        {
            _byName[key] = (template, precedence);
            return true;
        }

        if (existing.Precedence != precedence)
        {
            return true;
        }

        problem = new SchematronProblem(
            SchematronDiagnosticCodes.LetDuplicate,
            $"The template '{template.DisplayName}' is declared more than once at the same import precedence; the other declaration is at line {existing.Template.Location.Line}.",
            template.Location,
            "XTSE0660"
        );
        return false;
    }

    /// <summary>Creates the table from a copy of the templates added so far.</summary>
    /// <returns>The table.</returns>
    /// <param name="packages">What each owner sees of the used packages, or <see langword="null"/> for none.</param>
    internal XsltTemplateTable Build(XsltPackageViews? packages = null)
    {
        if (_byName.Count == 0 && _rules.Count == 0 && _modes.Count == 0)
        {
            return XsltTemplateTable.Empty;
        }

        var byName = new Dictionary<(string Owner, XPathQName Name), XsltTemplateComponent>(_byName.Count);
        foreach (var pair in _byName)
        {
            byName.Add(pair.Key, pair.Value.Template);
        }

        var modes = new Dictionary<string, XsltModeComponent>(_modes.Count, StringComparer.Ordinal);
        foreach (var pair in _modes)
        {
            modes.Add(pair.Key, pair.Value.Mode);
        }

        return new XsltTemplateTable(byName, _rules.ToArray(), modes, VisibleModes(packages));
    }

    // The public modes that each owner accepted from a used package: (viewing package, mode key) to the package that declared the mode.
    private static Dictionary<(string Viewer, string Mode), string>? VisibleModes(XsltPackageViews? packages)
    {
        if (packages is null)
        {
            return null;
        }

        Dictionary<(string Viewer, string Mode), string>? visible = null;
        foreach (var viewer in packages.Owners)
        {
            foreach (var component in packages.ViewOf(viewer))
            {
                if (component.Kind == XsltComponentKind.Mode)
                {
                    visible ??= [];
                    visible[(XsltPackageViews.PackageOf(viewer), XsltModes.KeyOf(component.Name))] =
                        XsltPackageViews.PackageOf(component.Owner);
                }
            }
        }

        return visible;
    }
}
