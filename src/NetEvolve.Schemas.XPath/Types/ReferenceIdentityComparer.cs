namespace NetEvolve.Schemas.XPath.Types;

using System.Collections.Generic;
using System.Runtime.CompilerServices;

/// <summary>Compares objects by reference, which the type definitions of a schema need as dictionary keys on every target framework.</summary>
internal sealed class ReferenceIdentityComparer : IEqualityComparer<object>
{
    /// <summary>Gets the one instance.</summary>
    internal static ReferenceIdentityComparer Instance { get; } = new();

    private ReferenceIdentityComparer() { }

    /// <inheritdoc />
    public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

    /// <inheritdoc />
    public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
}
