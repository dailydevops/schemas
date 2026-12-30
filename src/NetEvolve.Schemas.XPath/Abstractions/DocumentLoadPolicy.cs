namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>How a document load reaches what is external: the load of XPath 4.0 reads the document type declaration and gates every external request.</summary>
internal readonly struct DocumentLoadPolicy
{
    /// <summary>Initializes a new instance of the <see cref="DocumentLoadPolicy"/> struct.</summary>
    /// <param name="version40"><see langword="true"/> for <c>fn:doc</c> and <c>fn:doc-available</c> of XPath 4.0; <see langword="false"/> for the load of XPath 3.1 and lower and for <c>document()</c>.</param>
    /// <param name="allowExternalEntities">The switch of the host, <see cref="Context.XPathEvaluationContext.AllowExternalEntities"/>: the external subset and the entities need it in addition to <c>trust-external</c>.</param>
    internal DocumentLoadPolicy(bool version40, bool allowExternalEntities)
    {
        Version40 = version40;
        AllowExternalEntities = allowExternalEntities;
    }

    /// <summary>Gets a value indicating whether this is the load of XPath 4.0.</summary>
    internal bool Version40 { get; }

    /// <summary>Gets a value indicating whether the host allows external entities.</summary>
    internal bool AllowExternalEntities { get; }
}
