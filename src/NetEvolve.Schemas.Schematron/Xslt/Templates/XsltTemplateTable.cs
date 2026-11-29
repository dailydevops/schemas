namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The named templates of a compiled schema by expanded name, after the import precedence was applied. Immutable and thread-safe; it
/// is created by <see cref="XsltTemplateTableBuilder"/>.
/// </summary>
internal sealed class XsltTemplateTable
{
    /// <summary>The table of a schema without a named template.</summary>
    internal static readonly XsltTemplateTable Empty = new([]);

    private readonly Dictionary<XPathQName, XsltTemplateComponent> _byName;

    internal XsltTemplateTable(Dictionary<XPathQName, XsltTemplateComponent> byName)
    {
        ArgumentNullException.ThrowIfNull(byName);

        _byName = byName;
        foreach (var template in byName.Values)
        {
            SlotEnd = Math.Max(SlotEnd, template.SlotBase + template.SlotCount);
        }
    }

    /// <summary>Gets the number of templates.</summary>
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
