namespace NetEvolve.Schemas.Schematron.Seams;

using System;

/// <summary>An opaque compiled expression, owned by the binding that compiled it.</summary>
internal abstract class QueryExpression
{
    /// <summary>Gets the variable slots the expression reads directly; empty when it reads none.</summary>
    internal virtual ReadOnlySpan<int> ReferencedSlots => default;

    /// <summary>Returns this expression for a construct at <paramref name="location"/>, where a dynamic problem of a run is reported; a binding without locations returns itself.</summary>
    /// <param name="location">The location of the construct that holds the expression.</param>
    /// <returns>The expression.</returns>
    internal virtual QueryExpression At(DocumentLocation location) => this;
}
