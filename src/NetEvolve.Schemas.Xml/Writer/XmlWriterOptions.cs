namespace NetEvolve.Schemas.Xml.Writer;

using System;
using System.Collections.Generic;

/// <summary>Immutable options of an <see cref="XmlWriter"/>.</summary>
public sealed class XmlWriterOptions
{
    /// <summary>Initializes a new instance of the <see cref="XmlWriterOptions"/> class.</summary>
    /// <param name="canonical">Whether to produce the documented subset of the canonical form of the W3C XML Conformance Test Suite.</param>
    /// <param name="encoding">The encoding of byte output; ignored for character output and, in canonical mode, always UTF-8.</param>
    /// <param name="omitXmlDeclaration">Whether to leave out the XML declaration; canonical mode always does.</param>
    /// <param name="canonicalization">The W3C canonicalization method; anything but <see cref="XmlCanonicalizationMethod.None"/> takes precedence over <paramref name="canonical"/>.</param>
    /// <param name="inclusiveNamespacePrefixes">The prefixes (<c>#default</c> for the default namespace) that exclusive canonicalization treats as inclusive; only valid with an exclusive method.</param>
    /// <exception cref="ArgumentException"><paramref name="inclusiveNamespacePrefixes"/> has entries but <paramref name="canonicalization"/> is not exclusive.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="canonicalization"/> is not a defined value.</exception>
    public XmlWriterOptions(
        bool canonical = false,
        XmlWriterEncoding encoding = XmlWriterEncoding.Utf8,
        bool omitXmlDeclaration = false,
        XmlCanonicalizationMethod canonicalization = XmlCanonicalizationMethod.None,
        IEnumerable<string>? inclusiveNamespacePrefixes = null
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative((int)canonicalization);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            (int)canonicalization,
            (int)XmlCanonicalizationMethod.Exclusive10WithComments
        );

        var prefixes = new List<string>();
        foreach (var prefix in inclusiveNamespacePrefixes ?? [])
        {
            ArgumentNullException.ThrowIfNull(prefix);
            prefixes.Add(prefix);
        }

        if (
            prefixes.Count > 0
            && canonicalization
                is not (XmlCanonicalizationMethod.Exclusive10 or XmlCanonicalizationMethod.Exclusive10WithComments)
        )
        {
#pragma warning disable RS0030 // Explicit check: no ArgumentException.ThrowIf* guard expresses a cross-parameter rule.
            throw new ArgumentException(
                "Inclusive namespace prefixes are only valid with exclusive canonicalization.",
                nameof(inclusiveNamespacePrefixes)
            );
#pragma warning restore RS0030
        }

        Canonical = canonical;
        Encoding = encoding;
        OmitXmlDeclaration = omitXmlDeclaration;
        Canonicalization = canonicalization;
        InclusiveNamespacePrefixes = prefixes.AsReadOnly();
    }

    /// <summary>Gets the default options: plain output, UTF-8, with the XML declaration when the document has one.</summary>
    public static XmlWriterOptions Default { get; } = new();

    /// <summary>Gets a value indicating whether canonical output is produced.</summary>
    public bool Canonical { get; }

    /// <summary>Gets the encoding of byte output.</summary>
    public XmlWriterEncoding Encoding { get; }

    /// <summary>Gets a value indicating whether the XML declaration is left out.</summary>
    public bool OmitXmlDeclaration { get; }

    /// <summary>Gets the W3C canonicalization method; output is UTF-8 without a byte order mark when it is not <see cref="XmlCanonicalizationMethod.None"/>.</summary>
    public XmlCanonicalizationMethod Canonicalization { get; }

    /// <summary>Gets the prefixes that exclusive canonicalization treats as inclusive; <c>#default</c> names the default namespace.</summary>
    public IReadOnlyCollection<string> InclusiveNamespacePrefixes { get; }
}
