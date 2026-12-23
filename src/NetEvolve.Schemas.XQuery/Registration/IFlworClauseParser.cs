namespace NetEvolve.Schemas.XQuery.Registration;

using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>Parses one clause of a FLWOR expression; a feature registers one in <see cref="XQueryExtensions.FlworClauseParsers"/>, so a clause is added without editing the FLWOR parser.</summary>
/// <remarks>The contract is the one of the expression handlers: decline without consuming a token, or consume the clause.</remarks>
internal interface IFlworClauseParser
{
    /// <summary>Tries to parse a clause at the current token.</summary>
    /// <param name="parser">The parser.</param>
    /// <param name="clause">The clause when the parser took it.</param>
    /// <returns><see langword="true"/> when the parser consumed a clause.</returns>
    bool TryParse(ref ExpressionParser parser, out FlworClause? clause);
}
