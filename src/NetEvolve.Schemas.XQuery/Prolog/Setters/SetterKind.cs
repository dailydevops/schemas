namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

/// <summary>The kind of a setter declaration (XQuery 1.0, section 4); each kind may appear once in a prolog.</summary>
internal enum SetterKind
{
    /// <summary><c>declare boundary-space</c> (section 4.3).</summary>
    BoundarySpace,

    /// <summary><c>declare default collation</c> (section 4.4).</summary>
    DefaultCollation,

    /// <summary><c>declare base-uri</c> (section 4.5).</summary>
    BaseUri,

    /// <summary><c>declare construction</c> (section 4.6).</summary>
    Construction,

    /// <summary><c>declare ordering</c> (section 4.8).</summary>
    OrderingMode,

    /// <summary><c>declare default order</c> (section 4.9).</summary>
    EmptyOrder,

    /// <summary><c>declare copy-namespaces</c> (section 4.10).</summary>
    CopyNamespaces,
}
