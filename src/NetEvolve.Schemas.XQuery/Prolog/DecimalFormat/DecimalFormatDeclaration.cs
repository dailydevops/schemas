namespace NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The declaration <c>declare decimal-format name property="value" ...;</c> or <c>declare default decimal-format ...;</c> (XQuery 3.0,
/// "Decimal Format Declaration"). It is a setter, so it belongs to the first part of the prolog.
/// </summary>
internal sealed class DecimalFormatDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="DecimalFormatDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="isDefault"><see langword="true"/> for the unnamed format.</param>
    /// <param name="prefix">The prefix of the format name, the empty string when it has none.</param>
    /// <param name="localName">The local part of the format name, the empty string for the unnamed format.</param>
    /// <param name="namespaceName">The namespace of a format named by a <c>URIQualifiedName</c>, <see langword="null"/> otherwise.</param>
    /// <param name="nameSpan">The offset and length of the format name.</param>
    /// <param name="properties">The properties in source order.</param>
    /// <param name="hasExponentSeparator"><see langword="true"/> when the declaration is read at XQuery 3.1 or later, which adds the exponent separator.</param>
    /// <param name="allowsRenditions"><see langword="true"/> when the declaration is read at XQuery 4.0, which allows strings of more than one character.</param>
    public DecimalFormatDeclaration(
        SourceSpan location,
        bool isDefault,
        string prefix,
        string localName,
        string? namespaceName,
        SourceSpan nameSpan,
        IReadOnlyList<DecimalFormatProperty> properties,
        bool hasExponentSeparator = false,
        bool allowsRenditions = false
    )
        : base(location)
    {
        IsDefault = isDefault;
        Prefix = prefix;
        LocalName = localName;
        NamespaceName = namespaceName;
        NameSpan = nameSpan;
        Properties = properties;
        HasExponentSeparator = hasExponentSeparator;
        AllowsRenditions = allowsRenditions;
    }

    /// <inheritdoc/>
    public override bool IsFirstPart => true;

    /// <summary>Gets a value indicating whether the declaration is the unnamed (default) format.</summary>
    public bool IsDefault { get; }

    /// <summary>Gets the prefix of the format name, the empty string when it has none.</summary>
    public string Prefix { get; }

    /// <summary>Gets the local part of the format name, the empty string for the unnamed format.</summary>
    public string LocalName { get; }

    /// <summary>Gets the namespace of a format named by a <c>URIQualifiedName</c>, <see langword="null"/> when the name is lexical.</summary>
    public string? NamespaceName { get; }

    /// <summary>Gets the offset and length of the format name.</summary>
    public SourceSpan NameSpan { get; }

    /// <summary>Gets the properties in source order.</summary>
    public IReadOnlyList<DecimalFormatProperty> Properties { get; }

    /// <summary>Gets a value indicating whether the format has the exponent separator (XQuery 3.1 and later), which then must differ from the other characters.</summary>
    public bool HasExponentSeparator { get; }

    /// <summary>Gets a value indicating whether a property may be <c>marker:rendition</c> and the minus sign any string (XQuery 4.0).</summary>
    public bool AllowsRenditions { get; }
}
