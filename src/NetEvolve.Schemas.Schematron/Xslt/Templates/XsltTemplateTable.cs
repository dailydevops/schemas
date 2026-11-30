namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The templates of a compiled schema: the named ones by expanded name, after the import precedence was applied, and the matching ones
/// in declaration order. Immutable and thread-safe; it is created by <see cref="XsltTemplateTableBuilder"/>.
/// </summary>
internal sealed class XsltTemplateTable
{
    /// <summary>The table of a schema without a named template.</summary>
    internal static readonly XsltTemplateTable Empty = new([], []);

    private readonly Dictionary<XPathQName, XsltTemplateComponent> _byName;

    internal XsltTemplateTable(Dictionary<XPathQName, XsltTemplateComponent> byName, XsltMatchRule[] rules)
    {
        ArgumentNullException.ThrowIfNull(byName);
        ArgumentNullException.ThrowIfNull(rules);

        _byName = byName;
        Rules = rules;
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

    /// <summary>Gets the number of named templates.</summary>
    internal int Count => _byName.Count;

    /// <summary>Gets the first slot above every slot of every template.</summary>
    internal int SlotEnd { get; }

    /// <summary>Finds the template with a name.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="template">The template when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when a template has that name.</returns>
    internal bool TryGet(in XPathQName name, out XsltTemplateComponent template) =>
        _byName.TryGetValue(name, out template!);
}
