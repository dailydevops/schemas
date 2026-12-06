#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System;

/// <summary>The value constraint of an element or attribute declaration or an attribute use. <see langword="default"/> is no constraint.</summary>
public readonly struct XsdValueConstraint : IEquatable<XsdValueConstraint>
{
    /// <summary>Initializes a new instance of the <see cref="XsdValueConstraint"/> struct.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="value">The lexical value, required unless <paramref name="kind"/> is <see cref="XsdValueConstraintKind.None"/>.</param>
    public XsdValueConstraint(XsdValueConstraintKind kind, string? value)
    {
        if (kind != XsdValueConstraintKind.None)
        {
            ArgumentNullException.ThrowIfNull(value);
        }

        Kind = kind;
        Value = kind == XsdValueConstraintKind.None ? null : value;
    }

    /// <summary>Gets the kind.</summary>
    public XsdValueConstraintKind Kind { get; }

    /// <summary>Gets the lexical value, <see langword="null"/> when <see cref="Kind"/> is <see cref="XsdValueConstraintKind.None"/>.</summary>
    public string? Value { get; }

    /// <inheritdoc />
    public bool Equals(XsdValueConstraint other) =>
        Kind == other.Kind && string.Equals(Value, other.Value, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdValueConstraint other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => ((int)Kind * 397) ^ StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);

    /// <summary>Determines whether two constraints are equal.</summary>
    /// <param name="left">The first constraint.</param>
    /// <param name="right">The second constraint.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XsdValueConstraint left, XsdValueConstraint right) => left.Equals(right);

    /// <summary>Determines whether two constraints differ.</summary>
    /// <param name="left">The first constraint.</param>
    /// <param name="right">The second constraint.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XsdValueConstraint left, XsdValueConstraint right) => !left.Equals(right);
}
