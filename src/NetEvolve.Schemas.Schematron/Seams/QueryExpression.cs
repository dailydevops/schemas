namespace NetEvolve.Schemas.Schematron.Seams;

using System;

/// <summary>An opaque compiled expression, owned by the binding that compiled it.</summary>
internal abstract class QueryExpression
{
    /// <summary>Gets the variable slots the expression reads directly; empty when it reads none.</summary>
    internal virtual ReadOnlySpan<int> ReferencedSlots => default;

    /// <summary>
    /// Tells whether the expression reads <paramref name="slot"/> only inside the body of an inline function, where the read happens when the
    /// function is called and not when the expression is evaluated (XSLT 4.0: a global variable may refer to itself in a recursive inline function).
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <returns><see langword="true"/> when no read of the slot is needed to compute the value; <see langword="false"/> by default.</returns>
    internal virtual bool ReadsSlotOnlyInFunctionBody(int slot) => false;

    /// <summary>Returns this expression for a construct at <paramref name="location"/>, where a dynamic problem of a run is reported; a binding without locations returns itself.</summary>
    /// <param name="location">The location of the construct that holds the expression.</param>
    /// <returns>The expression.</returns>
    internal virtual QueryExpression At(DocumentLocation location) => this;
}
