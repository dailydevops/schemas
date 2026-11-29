namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Collects the named templates of one schema. Two templates with the same expanded name at the same import precedence are the static
/// error XTSE0660; the one of the higher precedence wins, and one of a lower precedence is ignored (XSLT 2.0 section 10.1).
/// </summary>
internal sealed class XsltTemplateTableBuilder
{
    private readonly Dictionary<XPathQName, (XsltTemplateComponent Template, int Precedence)> _byName = [];

    /// <summary>Adds a template.</summary>
    /// <param name="template">The template.</param>
    /// <param name="precedence">The import precedence of its module; a higher number wins.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>: NES3200 with <c>XTSE0660</c>.</param>
    /// <returns><see langword="false"/> when a template of the same name and precedence is already added.</returns>
    internal bool TryAdd(XsltTemplateComponent template, int precedence, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(template);

        problem = default;
        if (!_byName.TryGetValue(template.Name, out var existing) || precedence > existing.Precedence)
        {
            _byName[template.Name] = (template, precedence);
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
    internal XsltTemplateTable Build()
    {
        if (_byName.Count == 0)
        {
            return XsltTemplateTable.Empty;
        }

        var byName = new Dictionary<XPathQName, XsltTemplateComponent>(_byName.Count);
        foreach (var pair in _byName)
        {
            byName.Add(pair.Key, pair.Value.Template);
        }

        return new XsltTemplateTable(byName);
    }
}
