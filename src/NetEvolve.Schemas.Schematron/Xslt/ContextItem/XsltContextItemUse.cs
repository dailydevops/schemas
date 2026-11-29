namespace NetEvolve.Schemas.Schematron.Xslt.ContextItem;

/// <summary>The <c>use</c> attribute of <c>xsl:global-context-item</c> and <c>xsl:context-item</c>.</summary>
internal enum XsltContextItemUse
{
    /// <summary>The context item may be absent; <c>optional</c>, the default.</summary>
    Optional,

    /// <summary>The context item must be present.</summary>
    Required,

    /// <summary>The context item is absent.</summary>
    Absent,
}
