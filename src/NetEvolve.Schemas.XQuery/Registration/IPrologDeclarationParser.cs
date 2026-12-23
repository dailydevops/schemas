namespace NetEvolve.Schemas.XQuery.Registration;

using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>Parses one kind of prolog declaration, such as <c>declare namespace</c>; a feature registers one in <see cref="XQueryExtensions.PrologDeclarationParsers"/>.</summary>
/// <remarks>
/// A parser is called at a <c>declare</c> or <c>import</c> keyword. It returns <see langword="false"/> when the keywords after it are not its own, and the
/// cursor goes back to where it was. Once it has read its own keywords it owns the declaration: it consumes it up to and including the
/// separator, and a syntax error is an XPST0003 exception (<see cref="PrologCursor"/> raises it).
/// </remarks>
internal interface IPrologDeclarationParser
{
    /// <summary>Tries to parse a declaration at the cursor.</summary>
    /// <param name="cursor">The cursor, at the <c>declare</c> or <c>import</c> keyword.</param>
    /// <param name="declaration">The declaration when the parser took it.</param>
    /// <returns><see langword="true"/> when the parser consumed a declaration.</returns>
    bool TryParse(PrologCursor cursor, out PrologDeclaration? declaration);
}
