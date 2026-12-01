#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the annotated result and its annotations (design #146 DP-1, DP-18)

namespace NetEvolve.Schemas.Xsd;

using System;
using System.Globalization;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

/// <summary>The expanded name of a type annotation.</summary>
/// <remarks>
/// An anonymous type gets an implementation-defined synthetic name, <see cref="IsAnonymous"/> stays <see langword="true"/>: the namespace is
/// <c>urn:netevolve:schemas:xsd:anonymous:</c> plus the escaped system identifier of the schema document (empty for a document without one),
/// the local name is <c>type-n</c>, where <c>n</c> is the one-based position of the type among all anonymous simple and complex types of that
/// document in start-tag order. Adding an unrelated document does not change it. A chameleon document included twice numbers its types once
/// per inclusion in build order. A type that was not compiled from a document keeps empty names. The typed value and the data model type of
/// such a node follow the nearest built-in ancestor.
/// </remarks>
public readonly struct XsdTypeName : IEquatable<XsdTypeName>
{
    /// <summary>The name of an anonymous type.</summary>
    internal static readonly XsdTypeName Anonymous = new(string.Empty, string.Empty, true);

    /// <summary>Derives the synthetic name of an anonymous type: <c>urn:netevolve:schemas:xsd:anonymous:</c> plus the escaped document system identifier, and <c>type-n</c>.</summary>
    internal static XsdTypeName ForAnonymous(IXsdComponent? type)
    {
        var ordinal = type switch
        {
            ComplexTypeDefinition complex => complex.AnonymousOrdinal,
            SimpleTypeDefinition simple => simple.AnonymousOrdinal,
            _ => 0,
        };

        return ordinal == 0
            ? Anonymous
            : new XsdTypeName(
                AnonymousNamespacePrefix + Uri.EscapeDataString(type!.Location.Source ?? string.Empty),
                $"type-{ordinal.ToString(CultureInfo.InvariantCulture)}",
                true
            );
    }

    private const string AnonymousNamespacePrefix = "urn:netevolve:schemas:xsd:anonymous:";

    private readonly string? _namespaceName;
    private readonly string? _localName;

    internal XsdTypeName(string namespaceName, string localName, bool isAnonymous)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);
        ArgumentNullException.ThrowIfNull(localName);

        _namespaceName = namespaceName;
        _localName = localName;
        IsAnonymous = isAnonymous;
    }

    /// <summary>Gets the namespace name, empty for no namespace and for <see langword="default"/>.</summary>
    public string NamespaceName => _namespaceName ?? string.Empty;

    /// <summary>Gets the local name, empty for <see langword="default"/>.</summary>
    public string LocalName => _localName ?? string.Empty;

    /// <summary>Gets a value indicating whether the type is anonymous.</summary>
    public bool IsAnonymous { get; }

    /// <inheritdoc />
    public bool Equals(XsdTypeName other) =>
        IsAnonymous == other.IsAnonymous
        && string.Equals(NamespaceName, other.NamespaceName, StringComparison.Ordinal)
        && string.Equals(LocalName, other.LocalName, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdTypeName other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        unchecked(
            (
                (
                    (StringComparer.Ordinal.GetHashCode(NamespaceName) * 31)
                    + StringComparer.Ordinal.GetHashCode(LocalName)
                ) * 31
            ) + (IsAnonymous ? 1 : 0)
        );

    /// <summary>Determines whether two names are equal.</summary>
    /// <param name="left">The first name.</param>
    /// <param name="right">The second name.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XsdTypeName left, XsdTypeName right) => left.Equals(right);

    /// <summary>Determines whether two names differ.</summary>
    /// <param name="left">The first name.</param>
    /// <param name="right">The second name.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XsdTypeName left, XsdTypeName right) => !left.Equals(right);
}
