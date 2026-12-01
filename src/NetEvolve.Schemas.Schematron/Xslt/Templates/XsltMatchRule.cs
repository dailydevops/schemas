namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

/// <summary>A matching template with the import precedence of its module and its position in the declaration order.</summary>
internal readonly struct XsltMatchRule
{
    internal XsltMatchRule(XsltTemplateComponent template, int precedence, int ordinal, int? firstImported = null)
    {
        ArgumentNullException.ThrowIfNull(template);

        Template = template;
        Precedence = precedence;
        Ordinal = ordinal;
        FirstImported = firstImported ?? precedence;
    }

    /// <summary>Gets the template; its <see cref="XsltTemplateComponent.Match"/> is set.</summary>
    internal XsltTemplateComponent Template { get; }

    /// <summary>Gets the import precedence of the module; a higher number wins.</summary>
    internal int Precedence { get; }

    /// <summary>Gets the index of the rule in the declaration order of the stylesheet.</summary>
    internal int Ordinal { get; }

    /// <summary>Gets the lowest import precedence of the modules that the module of the rule imports; <c>xsl:apply-imports</c> chooses among the precedences from it up to just below <see cref="Precedence"/>.</summary>
    internal int FirstImported { get; }
}
