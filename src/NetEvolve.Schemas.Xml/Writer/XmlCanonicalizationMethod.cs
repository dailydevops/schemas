namespace NetEvolve.Schemas.Xml.Writer;

/// <summary>The W3C canonicalization method an <see cref="XmlWriter"/> applies to its output.</summary>
/// <remarks>
/// For whole documents, which are all the push sink models, Canonical XML 1.1 produces the same bytes as Canonical XML
/// 1.0: the differences concern <c>xml:id</c> and <c>xml:base</c> handling for document subsets only.
/// </remarks>
public enum XmlCanonicalizationMethod
{
    /// <summary>No W3C canonicalization; the <see cref="XmlWriterOptions.Canonical"/> flag decides the output form.</summary>
    None = 0,

    /// <summary>Canonical XML Version 1.0 without comments.</summary>
    Xml10,

    /// <summary>Canonical XML Version 1.0 with comments.</summary>
    Xml10WithComments,

    /// <summary>Canonical XML Version 1.1 without comments.</summary>
    Xml11,

    /// <summary>Canonical XML Version 1.1 with comments.</summary>
    Xml11WithComments,

    /// <summary>Exclusive XML Canonicalization Version 1.0 without comments.</summary>
    Exclusive10,

    /// <summary>Exclusive XML Canonicalization Version 1.0 with comments.</summary>
    Exclusive10WithComments,
}
