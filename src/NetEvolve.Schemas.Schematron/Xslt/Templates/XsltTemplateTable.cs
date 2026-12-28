namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The templates of a compiled schema: the named ones by expanded name, after the import precedence was applied, and the matching ones
/// in declaration order. Immutable and thread-safe; it is created by <see cref="XsltTemplateTableBuilder"/>.
/// </summary>
internal sealed class XsltTemplateTable
{
    /// <summary>The table of a schema without a named template.</summary>
    internal static readonly XsltTemplateTable Empty = new([], []);

    private readonly Dictionary<(string Owner, XPathQName Name), XsltTemplateComponent> _byName;

    private readonly Dictionary<string, XsltModeComponent>? _modes;

    private readonly Dictionary<(string Viewer, string Mode), string>? _visibleModes;

    internal XsltTemplateTable(
        Dictionary<(string Owner, XPathQName Name), XsltTemplateComponent> byName,
        XsltMatchRule[] rules,
        Dictionary<string, XsltModeComponent>? modes = null,
        Dictionary<(string Viewer, string Mode), string>? visibleModes = null
    )
    {
        ArgumentNullException.ThrowIfNull(byName);
        ArgumentNullException.ThrowIfNull(rules);

        _byName = byName;
        Rules = rules;
        _modes = modes;
        _visibleModes = visibleModes;
        foreach (var template in byName.Values)
        {
            SlotEnd = Math.Max(SlotEnd, template.SlotBase + template.SlotCount);
        }

        foreach (var rule in rules)
        {
            SlotEnd = Math.Max(SlotEnd, rule.Template.SlotBase + rule.Template.SlotCount);
        }
    }

    /// <summary>Gets the matching templates in declaration order.</summary>
    internal XsltMatchRule[] Rules { get; }

    /// <summary>Gets the declaration of a mode.</summary>
    /// <param name="key">The key of the mode.</param>
    /// <returns>The <c>xsl:mode</c> declaration, or <see cref="XsltModeComponent.Implicit"/> for a mode that is not declared.</returns>
    /// <param name="owner">The package whose component asks, empty for the stylesheet.</param>
    internal XsltModeComponent ModeOf(string key, string owner = "")
    {
        if (_modes is null)
        {
            return XsltModeComponent.Implicit;
        }

        // A mode of the owner wins; else the declaration of the public mode that the owner accepted from a package (#2344).
        if (_modes.TryGetValue(ModeKey(owner, key), out var mode))
        {
            return mode;
        }

        return PackageOfMode(owner, key) is { } package && _modes.TryGetValue(ModeKey(package, key), out mode)
            ? mode
            : XsltModeComponent.Implicit;
    }

    /// <summary>Whether any mode is declared streamable.</summary>
    internal bool HasStreamableMode
    {
        get
        {
            if (_modes is not null)
            {
                foreach (var mode in _modes.Values)
                {
                    if (mode.Streamable)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>Whether a mode is declared streamable and every template rule of it is guaranteed to be streamable (#2509).</summary>
    /// <param name="key">The key of the mode.</param>
    /// <param name="owner">The package whose component asks, empty for the stylesheet.</param>
    internal bool IsStreamed(string key, string owner = "")
    {
        if (!ModeOf(key, owner).Streamable)
        {
            return false;
        }

        foreach (var rule in Rules)
        {
            if (rule.Template.NotStreamableReason is not null && rule.Template.AppliesTo(key))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Gets the package whose public mode a package or the stylesheet accepted, whose matching templates join the mode of the owner.</summary>
    /// <param name="owner">The package whose component asks, empty for the stylesheet.</param>
    /// <param name="key">The key of the mode.</param>
    /// <returns>The package that declared the mode, or <see langword="null"/> when the owner accepted no public mode of that name.</returns>
    internal string? PackageOfMode(string owner, string key) =>
        _visibleModes is not null && _visibleModes.TryGetValue((owner, key), out var package) ? package : null;

    /// <summary>Gets the key under which a mode is kept: the modes of a package live under the package.</summary>
    /// <param name="owner">The package, empty for the stylesheet.</param>
    /// <param name="key">The key of the mode.</param>
    /// <returns>The key.</returns>
    internal static string ModeKey(string owner, string key) =>
        owner.Length == 0 ? key : string.Concat(XsltPackageViews.PackageOf(owner), "\0", key);

    /// <summary>Gets the number of named templates.</summary>
    internal int Count => _byName.Count;

    /// <summary>Gets the first slot above every slot of every template.</summary>
    internal int SlotEnd { get; }

    /// <summary>Finds the template with a name.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="template">The template when the result is <see langword="true"/>.</param>
    /// <param name="owner">The owner that declared the template: empty for the principal module, the package otherwise (DEF-13).</param>
    /// <returns><see langword="true"/> when a template of that owner has that name.</returns>
    internal bool TryGet(in XPathQName name, out XsltTemplateComponent template, string owner = "") =>
        _byName.TryGetValue((owner, name), out template!);
}
