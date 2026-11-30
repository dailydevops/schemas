namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

/// <summary>A matching template with the import precedence of its module and its position in the declaration order.</summary>
internal readonly struct XsltMatchRule
{
    internal XsltMatchRule(XsltTemplateComponent template, int precedence, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(template);

        Template = template;
        Precedence = precedence;
        Ordinal = ordinal;
    }

    /// <summary>Gets the template; its <see cref="XsltTemplateComponent.Match"/> is set.</summary>
    internal XsltTemplateComponent Template { get; }

    /// <summary>Gets the import precedence of the module; a higher number wins.</summary>
    internal int Precedence { get; }

    /// <summary>Gets the index of the rule in the declaration order of the stylesheet.</summary>
    internal int Ordinal { get; }
}
