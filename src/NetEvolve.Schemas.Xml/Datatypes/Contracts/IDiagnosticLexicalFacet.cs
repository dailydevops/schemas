namespace NetEvolve.Schemas.Xml.Datatypes.Contracts;

using System;

/// <summary>A lexical facet that can tell a mismatch from a check that could not be decided, such as a pattern match that reached its step ceiling.</summary>
/// <remarks>The descriptors use this interface when a facet implements it, and report the diagnostic beside the failed facet.</remarks>
public interface IDiagnosticLexicalFacet : ILexicalFacet
{
    /// <summary>Determines whether a lexical form satisfies the facet and reports why a check failed that is not a plain mismatch.</summary>
    /// <param name="lexical">The lexical form.</param>
    /// <param name="diagnostic">The diagnostic code when the check could not be decided, <see cref="DatatypeError.None"/> otherwise.</param>
    /// <returns><see langword="true"/> when satisfied.</returns>
    bool IsSatisfiedBy(ReadOnlySpan<char> lexical, out DatatypeError diagnostic);
}
