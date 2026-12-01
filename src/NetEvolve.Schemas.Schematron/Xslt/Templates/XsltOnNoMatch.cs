namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

/// <summary>The <c>on-no-match</c> value of an <c>xsl:mode</c> declaration: the built-in rule set of the mode (XSLT 3.0 section 6.6.1).</summary>
internal enum XsltOnNoMatch
{
    /// <summary>The default: elements and documents apply the templates to their children, text and attributes are copied as text.</summary>
    TextOnlyCopy,

    /// <summary>Every node is copied with its subtree.</summary>
    DeepCopy,

    /// <summary>Every node is copied without its subtree, and the templates are applied to the attributes and children of an element.</summary>
    ShallowCopy,

    /// <summary>A node and its subtree produce nothing.</summary>
    DeepSkip,

    /// <summary>A node produces nothing, and the templates are applied to the attributes and children of an element.</summary>
    ShallowSkip,

    /// <summary>A node that no template matches is the dynamic error XTDE0555.</summary>
    Fail,
}
