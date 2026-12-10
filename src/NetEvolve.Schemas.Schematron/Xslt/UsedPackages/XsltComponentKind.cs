namespace NetEvolve.Schemas.Schematron.Xslt.UsedPackages;

/// <summary>The kinds of component of a package that this version reaches through <c>xsl:use-package</c> (#2344).</summary>
internal enum XsltComponentKind
{
    /// <summary>A stylesheet function, named by its expanded name and arity.</summary>
    Function,

    /// <summary>A named template.</summary>
    Template,

    /// <summary>A global <c>xsl:variable</c> or <c>xsl:param</c>.</summary>
    Variable,
}
