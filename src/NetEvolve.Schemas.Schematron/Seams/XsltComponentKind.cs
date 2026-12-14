namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>The kinds of component of a package that this version reaches through <c>xsl:use-package</c> (#2344).</summary>
internal enum XsltComponentKind
{
    /// <summary>A stylesheet function, named by its expanded name and arity.</summary>
    Function,

    /// <summary>A named template.</summary>
    Template,

    /// <summary>A global <c>xsl:variable</c> or <c>xsl:param</c>.</summary>
    Variable,

    /// <summary>A mode with <c>visibility="public"</c> or <c>final</c>: its matching templates merge into the mode of a using module.</summary>
    Mode,

    /// <summary>An <c>xsl:attribute-set</c>: a component that a using module reaches through <c>use-attribute-sets</c>; an override replaces all its declarations.</summary>
    AttributeSet,

    /// <summary>An <c>xsl:accumulator</c>: a public or final one keeps its name in a using module, so <c>accumulator-before</c> and <c>accumulator-after</c> reach it.</summary>
    Accumulator,
}
