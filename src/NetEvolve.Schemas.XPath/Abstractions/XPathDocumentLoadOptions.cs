namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The per-call options of a document load: the options that <c>fn:doc</c> and <c>document()</c> take in XPath 4.0 and XSLT 4.0, and that
/// <c>xsl:source-document</c> and <c>xsl:merge-source</c> take as attributes. The type is immutable; <see cref="Default"/> holds the
/// defaults of the specification and every <c>With</c> method returns a copy, so the type can grow without breaking callers.
/// </summary>
/// <remarks>
/// The options never widen what a resolver serves: a resolver that denies a resource denies it under every option set (deny by default).
/// Limitation: the loader honors <see cref="DtdValidation"/> (the internal subset only; a document with an external subset is not valid
/// here) and <see cref="StripSpace"/>; <see cref="RetainLocation"/> is accepted and has no effect, because the loader keeps the position of
/// every element anyway, which <c>fn:location</c> reports; <see cref="XInclude"/> expands <c>xi:include</c> elements, and every target
/// is fetched through the resolver only under <see cref="TrustExternal"/> (without it an include that needs a fetch fails the load, and
/// the resolver is not asked); <see cref="XsdValidation"/> needs <see cref="XPathHostSlots.DocumentValidator"/>,
/// and <see cref="UseXsiSchemaLocation"/> has an effect only when validation takes place. Every option separates the pooled documents and reaches an
/// <see cref="IXPathOptionsAwareResourceResolver"/>.
/// </remarks>
public sealed class XPathDocumentLoadOptions
{
    private XPathDocumentLoadOptions() { }

    /// <summary>Gets the options with every option at its default: nothing is validated, included or trusted.</summary>
    public static XPathDocumentLoadOptions Default { get; } = new();

    /// <summary>Gets a value indicating whether DTD validation takes place (<c>dtd-validation</c>, default <see langword="false"/>).</summary>
    public bool DtdValidation { get; private set; }

    /// <summary>Gets a value indicating whether location information is requested for the nodes (<c>retain-location</c>, default <see langword="false"/>).</summary>
    public bool RetainLocation { get; private set; }

    /// <summary>Gets how whitespace-only text nodes are handled (<c>strip-space</c>, default <see cref="XPathSpaceStripping.Conditional"/>).</summary>
    public XPathSpaceStripping StripSpace { get; private set; }

    /// <summary>Gets a value indicating whether processing may fetch further external resources (<c>trust-external</c>, default <see langword="false"/>); it never overrides a refusal of the resolver.</summary>
    public bool TrustExternal { get; private set; }

    /// <summary>Gets a value indicating whether schema hints of the document are used (<c>use-xsi-schema-location</c>, default <see langword="false"/>).</summary>
    public bool UseXsiSchemaLocation { get; private set; }

    /// <summary>Gets a value indicating whether <c>xi:include</c> elements are expanded (<c>xinclude</c>, default <see langword="false"/>).</summary>
    public bool XInclude { get; private set; }

    /// <summary>Gets the XSD validation of the document (<c>xsd-validation</c>, default <see cref="XPathSchemaValidation.Skip"/>).</summary>
    public XPathSchemaValidation XsdValidation { get; private set; }

    /// <summary>
    /// Gets the type that the document element is validated against (<c>xsd-validation</c> mode <c>type Q{uri}local</c>, or the <c>type</c> attribute
    /// of <c>xsl:source-document</c>), or <see langword="null"/> for the modes without a type. A type implies <see cref="XPathSchemaValidation.Strict"/>.
    /// </summary>
    /// <remarks>Internal until a host needs it: only a validator that is an <see cref="IXPathTypedDocumentValidator"/> can honor it.</remarks>
    internal XPathQName? XsdType { get; private set; }

    /// <summary>Gets the part of a pool key that the options contribute: the zero-length string for <see cref="Default"/>, a stable text of the set options otherwise.</summary>
    internal string CacheKey =>
        !DtdValidation
        && !RetainLocation
        && StripSpace == XPathSpaceStripping.Conditional
        && !TrustExternal
        && !UseXsiSchemaLocation
        && !XInclude
        && XsdValidation == XPathSchemaValidation.Skip
        && XsdType is null
            ? string.Empty
            : string.Concat(
                DtdValidation ? "d" : "-",
                RetainLocation ? "l" : "-",
                StripSpace switch
                {
                    XPathSpaceStripping.None => "n",
                    XPathSpaceStripping.All => "a",
                    _ => "-",
                },
                TrustExternal ? "t" : "-",
                UseXsiSchemaLocation ? "x" : "-",
                XInclude ? "i" : "-",
                XsdValidation switch
                {
                    XPathSchemaValidation.Strict => "s",
                    XPathSchemaValidation.Lax => "l",
                    _ => "-",
                },
                // A named type separates the pooled documents from a strict load of the same URI and from every other type.
                XsdType is { } type
                    ? $"\0Q{{{type.NamespaceName}}}{type.LocalName}"
                    : string.Empty
            );

    /// <summary>Returns options with the <c>dtd-validation</c> option set.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The options; this instance when the value does not change.</returns>
    public XPathDocumentLoadOptions WithDtdValidation(bool value) =>
        value == DtdValidation ? this : Copy(this, o => o.DtdValidation = value);

    /// <summary>Returns options with the <c>retain-location</c> option set.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The options; this instance when the value does not change.</returns>
    public XPathDocumentLoadOptions WithRetainLocation(bool value) =>
        value == RetainLocation ? this : Copy(this, o => o.RetainLocation = value);

    /// <summary>Returns options with the <c>strip-space</c> option set.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The options; this instance when the value does not change.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not a member of <see cref="XPathSpaceStripping"/>.</exception>
    public XPathDocumentLoadOptions WithStripSpace(XPathSpaceStripping value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)value, (int)XPathSpaceStripping.Conditional);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)value, (int)XPathSpaceStripping.All);

        return value == StripSpace ? this : Copy(this, o => o.StripSpace = value);
    }

    /// <summary>Returns options with the <c>trust-external</c> option set.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The options; this instance when the value does not change.</returns>
    public XPathDocumentLoadOptions WithTrustExternal(bool value) =>
        value == TrustExternal ? this : Copy(this, o => o.TrustExternal = value);

    /// <summary>Returns options with the <c>use-xsi-schema-location</c> option set.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The options; this instance when the value does not change.</returns>
    public XPathDocumentLoadOptions WithUseXsiSchemaLocation(bool value) =>
        value == UseXsiSchemaLocation ? this : Copy(this, o => o.UseXsiSchemaLocation = value);

    /// <summary>Returns options with the <c>xinclude</c> option set.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The options; this instance when the value does not change.</returns>
    public XPathDocumentLoadOptions WithXInclude(bool value) =>
        value == XInclude ? this : Copy(this, o => o.XInclude = value);

    /// <summary>Returns options with the <c>xsd-validation</c> option set.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The options; this instance when the value does not change.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not a member of <see cref="XPathSchemaValidation"/>.</exception>
    public XPathDocumentLoadOptions WithXsdValidation(XPathSchemaValidation value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)value, (int)XPathSchemaValidation.Skip);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)value, (int)XPathSchemaValidation.Lax);

        return value == XsdValidation && XsdType is null ? this : Copy(this, o =>
            {
                o.XsdValidation = value;
                o.XsdType = null;
            });
    }

    /// <summary>Returns options that validate the document element against a named type (<c>xsd-validation</c> mode <c>type Q{uri}local</c>).</summary>
    /// <param name="name">The expanded name of the type.</param>
    /// <returns>The options; this instance when they already ask for the type.</returns>
    internal XPathDocumentLoadOptions WithXsdType(XPathQName name) =>
        XsdType == name && XsdValidation == XPathSchemaValidation.Strict ? this : Copy(this, o =>
            {
                o.XsdValidation = XPathSchemaValidation.Strict;
                o.XsdType = name;
            });

    private static XPathDocumentLoadOptions Copy(
        XPathDocumentLoadOptions source,
        Action<XPathDocumentLoadOptions> change
    )
    {
        var copy = new XPathDocumentLoadOptions
        {
            DtdValidation = source.DtdValidation,
            RetainLocation = source.RetainLocation,
            StripSpace = source.StripSpace,
            TrustExternal = source.TrustExternal,
            UseXsiSchemaLocation = source.UseXsiSchemaLocation,
            XInclude = source.XInclude,
            XsdValidation = source.XsdValidation,
            XsdType = source.XsdType,
        };
        change(copy);
        return copy;
    }
}
